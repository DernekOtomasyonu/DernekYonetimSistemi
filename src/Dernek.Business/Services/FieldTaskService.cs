using System.Data;
using Dernek.Data.Persistence;
using Dernek.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Dernek.Business.Services;

public sealed record FieldTaskInput(Guid CommandId, Guid OperationId, Guid PlanId, Guid AnimalId, string Title, DateTime DueUtc, Guid? LocationBasisId = null);
public sealed record FieldTaskCommand(Guid CommandId, Guid Revision, FieldTaskState State, Guid? GrantId = null,
    Guid? EvidenceId = null, string Note = "", DateTime? ClientUtc = null, int? LatitudeE5 = null, int? LongitudeE5 = null);
public sealed record TaskTarget(Guid PlanId, Guid AnimalId, string AnimalTag, Guid SiteId);
public sealed record WorkerGroup(Guid Id, string Name);
public sealed record WorkerShare(int Position, string Donor, string ShareCode, bool Eligible);
public sealed record WorkerTask(Guid Id, string Title, string AnimalTag, DateTime DueUtc, FieldTaskState State, Guid Revision, bool AllowsLocation, WorkerGroup? Group = null, List<WorkerShare>? Shares = null, bool RequiresReview = false);
public sealed record FieldWorkIssue(Guid TaskId, string Title, string Issue);

public sealed class FieldTaskService(DernekDbContext db, CampaignAnimalService registry, FieldStaffService staff)
{
    public async Task<List<TaskTarget>> TargetsAsync(Guid operation, CancellationToken ct = default)
    {
        var (id, _) = await registry.ScopeAsync(ct);
        await registry.EnsureOperationScopeAsync(id, operation, ct);
        return await Targets(id, operation).Distinct().ToListAsync(ct);
    }

    private IQueryable<TaskTarget> Targets(Guid id, Guid operation) =>
        from item in db.Set<CampaignAllocationItem>()
        join slot in db.Set<CampaignAnimalSlot>() on new { item.TenantId, Id = item.SlotId } equals new { slot.TenantId, Id = (Guid?)slot.Id }
        join animal in db.CampaignAnimals on new { slot.TenantId, Id = slot.AnimalId } equals new { animal.TenantId, animal.Id }
        where item.TenantId == id && item.OperationId == operation && item.Committed && !animal.Unavailable &&
            db.Set<CampaignAllocationPlan>().Any(p => p.TenantId == id && p.Id == item.PlanId && p.Status == AllocationPlanStatus.Committed) &&
            !db.Set<OperationFieldTask>().Any(t => t.TenantId == id && t.PlanId == item.PlanId && t.AnimalId == animal.Id &&
                t.State != FieldTaskState.Cancelled)
        select new TaskTarget(item.PlanId, animal.Id, animal.Tag, animal.SiteId);

    public async Task<List<OperationFieldTask>> ListAsync(Guid operation, CancellationToken ct = default)
    {
        var (id, _) = await registry.ScopeAsync(ct);
        await registry.EnsureOperationScopeAsync(id, operation, ct);
        return await db.Set<OperationFieldTask>().AsNoTracking().Where(x => x.TenantId == id && x.OperationId == operation)
            .OrderBy(x => x.DueUtc).ToListAsync(ct);
    }

    public async Task<Guid> CreateAsync(FieldTaskInput input, CancellationToken ct = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            var (id, actor) = await registry.ScopeAsync(ct);
            await registry.EnsureOperationScopeAsync(id, input.OperationId, ct);
            var title = input.Title?.Trim() ?? "";
            var prior = await db.Set<OperationFieldTask>().AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == id && x.Id == input.CommandId, ct);
            if (prior != null)
            {
                if (prior.CreatedBy == actor && prior.OperationId == input.OperationId && prior.PlanId == input.PlanId && prior.AnimalId == input.AnimalId
                    && prior.Title == title && prior.LocationBasisId == input.LocationBasisId && Math.Abs((prior.DueUtc - input.DueUtc).Ticks) < 10) return prior.Id;
                throw new InvalidOperationException("İşlem referansı kullanılmış.");
            }
            if (input.CommandId == Guid.Empty || title.Length is < 1 or > 160 || input.DueUtc.Kind != DateTimeKind.Utc)
                throw new InvalidOperationException("Görev adı ve UTC teslim zamanı gereklidir.");
            if (input.LocationBasisId.HasValue && !await db.EvidenceDocuments.AnyAsync(x => x.TenantId == id && x.Id == input.LocationBasisId, ct))
                throw new InvalidOperationException("Konum kaydı için dernek belgesi gereklidir.");
            var target = await Targets(id, input.OperationId).Where(x => x.PlanId == input.PlanId && x.AnimalId == input.AnimalId)
                .Distinct().SingleOrDefaultAsync(ct)
                ?? throw new InvalidOperationException("Etkin görevi olmayan kesinleşmiş bir plan hedefi seçin.");
            var task = new OperationFieldTask { Id = input.CommandId, TenantId = id, Code = $"TASK-{input.CommandId:N}", OperationId = input.OperationId,
                PlanId = input.PlanId, AnimalId = input.AnimalId, SiteId = target.SiteId, Title = title, CreatedBy = actor, DueUtc = input.DueUtc, LocationBasisId = input.LocationBasisId };
            await EnsureTargetAsync(task, ct);
            db.Add(task);
            AddEvent(task, actor, new(input.CommandId, task.Revision, FieldTaskState.Draft));
            await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); return task.Id;
        }
        catch { db.ChangeTracker.Clear(); throw; }
    }

    private IQueryable<FieldStaffGrant> Verified(Guid id, long telegramId) =>
        staff.ActiveMemberships(id, telegramId).Where(g => g.VerifiedAtUtc != null);

    public async Task<List<WorkerTask>> MineAsync(Guid tenantId, long signedId, CancellationToken ct = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var grants = Verified(tenantId, signedId);
        if (!await grants.AnyAsync(ct)) throw new UnauthorizedAccessException();
        var groups = registry.ActiveGroups(tenantId);
        var waterStages = from stage in db.Set<WaterStage>()
            join well in db.Set<WaterProject>() on new { stage.TenantId, stage.OperationId, Id = stage.WaterProjectId }
                equals new { well.TenantId, well.OperationId, well.Id }
            join project in db.ProjectEvents on new { well.TenantId, Id = well.ProjectEventId } equals new { project.TenantId, project.Id }
            where stage.TenantId == tenantId
            select new { stage.Id, stage.OperationId, WellId = well.Id, project.Title };
        var rows = await db.Set<OperationFieldTask>().AsNoTracking()
            .Where(t => t.TenantId == tenantId && t.State != FieldTaskState.Cancelled &&
                grants.Any(g => g.Id == t.GrantId && g.OperationId == t.OperationId && g.SiteId == t.SiteId))
            .OrderBy(t => t.DueUtc).ThenBy(t => t.Id)
            .Select(t => new
            {
                t.OperationId, t.PlanId, t.AnimalId, t.SiteId,
                Task = new WorkerTask(t.Id, t.Title,
                    t.AnimalId.HasValue ? db.CampaignAnimals.Where(a => a.TenantId == tenantId && a.Id == t.AnimalId &&
                        a.OperationId == t.OperationId && a.SiteId == t.SiteId).Select(a => a.Tag).First()
                        : db.Set<WaterStage>().Where(s => s.TenantId == tenantId && s.Id == t.WaterStageId &&
                            s.OperationId == t.OperationId).Select(s => s.Title).First(),
                    t.DueUtc, t.State, t.Revision, t.LocationBasisId.HasValue,
                    t.WaterStageId.HasValue
                        ? waterStages.Where(w => w.Id == t.WaterStageId && w.OperationId == t.OperationId)
                            .Select(w => new WorkerGroup(w.WellId, w.Title)).FirstOrDefault()
                        : groups.Where(g => g.OperationId == t.OperationId && g.AnimalId == t.AnimalId)
                            .Select(g => new WorkerGroup(g.GroupId, g.Name)).FirstOrDefault(), null, false)
            }).ToListAsync(ct);

        var roster = new Dictionary<(Guid Plan, Guid Animal), List<WorkerShare>>();
        var now = DateTime.UtcNow;
        foreach (var operation in rows.Where(t => t.PlanId != null && t.AnimalId != null).GroupBy(t => t.OperationId))
        {
            var targets = operation.Select(t => new ShareLifecycle.Target(t.PlanId!.Value, t.AnimalId!.Value, t.SiteId)).ToHashSet();
            var placements = await ShareLifecycle.PlacementIndexAsync(db, tenantId, operation.Key, ct, targets);
            if (placements.Count == 0) continue;
            var keys = placements.Keys.ToArray();
            var eligible = await ShareLifecycle.EligibleIdsAsync(db, tenantId, operation.Key, now, ct, keys);
            var shares = await db.CampaignShares.AsNoTracking().Where(s => s.TenantId == tenantId &&
                    s.Order.OperationId == operation.Key && keys.Contains(s.Id))
                .Select(s => new { s.Id, s.Code, s.Order.Donor.Name }).ToListAsync(ct);
            foreach (var share in shares)
            {
                var position = placements[share.Id];
                var key = (position.PlanId, position.AnimalId);
                if (!roster.TryGetValue(key, out var list)) roster[key] = list = [];
                list.Add(new(position.Number, share.Name, share.Code, eligible.Contains(share.Id)));
            }
        }
        await tx.CommitAsync(ct);
        return rows.Select(row =>
        {
            var shares = row.PlanId is Guid plan && row.AnimalId is Guid animal && roster.TryGetValue((plan, animal), out var list)
                ? list.OrderBy(s => s.Position).ToList() : [];
            return row.Task with
            {
                Shares = shares,
                RequiresReview = row.AnimalId.HasValue && (shares.Count == 0 || shares.Any(s => !s.Eligible))
            };
        }).ToList();
    }

    public async Task<LabelTarget> ResolveAssignedAsync(Guid tenantId, long signedId, LabelScan scan, CancellationToken ct)
    {
        if (scan.Value?.Length != 30 || !scan.Value.All(char.IsAsciiDigit)) throw new KeyNotFoundException();
        var hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.ASCII.GetBytes(scan.Value)));
        var label = await db.Set<OperationTrackingLabel>().AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenantId && x.TokenHash == hash && x.RevokedAtUtc == null, ct)
            ?? throw new KeyNotFoundException();
        var grants = Verified(tenantId, signedId);
        var assigned = db.Set<OperationFieldTask>().Where(t => t.TenantId == tenantId && t.OperationId == label.OperationId
            && t.State != FieldTaskState.Cancelled && grants.Any(g => g.Id == t.GrantId && g.OperationId == t.OperationId && g.SiteId == t.SiteId));
        if (label.WaterProjectId.HasValue)
        {
            var title = await (from well in db.Set<WaterProject>() join p in db.ProjectEvents on new { well.TenantId, Id = well.ProjectEventId } equals new { p.TenantId, p.Id }
                where well.TenantId == tenantId && well.Id == label.WaterProjectId && well.OperationId == label.OperationId &&
                    db.Set<WaterStage>().Any(s => s.TenantId == tenantId && s.WaterProjectId == well.Id && assigned.Any(t => t.WaterStageId == s.Id))
                select p.Title).SingleOrDefaultAsync(ct);
            return new(label.OperationId, null, null, title ?? throw new KeyNotFoundException(), label.WaterProjectId);
        }
        if (label.ShareId.HasValue)
        {
            var match = await (from item in db.Set<CampaignAllocationItem>()
                join slot in db.Set<CampaignAnimalSlot>() on new { item.TenantId, Id = item.SlotId } equals new { slot.TenantId, Id = (Guid?)slot.Id }
                join share in db.CampaignShares on new { item.TenantId, Id = item.ShareId } equals new { share.TenantId, share.Id }
                where item.TenantId == tenantId && item.OperationId == label.OperationId && item.ShareId == label.ShareId && item.Committed &&
                    share.Status != CampaignShareStatus.Cancelled && assigned.Any(t => t.PlanId == item.PlanId && t.AnimalId == slot.AnimalId)
                select new { share.Code, slot.AnimalId }).SingleOrDefaultAsync(ct) ?? throw new KeyNotFoundException();
            return new(label.OperationId, match.AnimalId, null, match.Code, null, label.ShareId);
        }
        string? name = label.AnimalId.HasValue
            ? await db.CampaignAnimals.Where(a => a.TenantId == tenantId && a.Id == label.AnimalId && !a.Unavailable && assigned.Any(t => t.AnimalId == a.Id)).Select(a => a.Tag).SingleOrDefaultAsync(ct)
            : await db.Set<CampaignAnimalGroup>().Where(g => g.TenantId == tenantId && g.Id == label.GroupId && !g.Cancelled &&
                db.Set<CampaignGroupMember>().Any(m => m.TenantId == tenantId && m.GroupId == g.Id && m.Active && assigned.Any(t => t.AnimalId == m.AnimalId))).Select(g => g.Name).SingleOrDefaultAsync(ct);
        return new(label.OperationId, label.AnimalId, label.GroupId, name ?? throw new KeyNotFoundException());
    }

    public async Task RemindAsync(Guid key, Guid revision, CancellationToken ct = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var (id, actor) = await registry.ScopeAsync(ct);
        var task = await LoadAsync(id, key, ct);
        await registry.EnsureOperationScopeAsync(id, task.OperationId, ct);
        if (task.GrantId == null || task.Revision != revision || task.State is not (FieldTaskState.Assigned or FieldTaskState.Accepted or FieldTaskState.Started or FieldTaskState.NeedsCorrection))
            throw new InvalidOperationException("Güncel ve açık bir saha görevi gereklidir.");
        if (!await db.TelegramSettings.AnyAsync(x => x.TenantId == id && x.Enabled && x.FieldNotificationsSinceUtc != null, ct))
            throw new InvalidOperationException("Saha bildirim bağlantısı gerekli.");
        if (await db.OperationEvents.AnyAsync(x => x.TenantId == id && x.AggregateId == key && x.Revision == revision && x.Kind == OperationEventKind.FieldTaskReminder, ct)) return;
        OperationOutbox.Append(db, id, actor, key, revision, OperationEventKind.FieldTaskReminder);
        db.AuditLogs.Add(new AuditLogEntry { TenantId = id, ActorUserId = actor, Code = $"AUD-{Guid.NewGuid():N}",
            ModuleLabel = "Saha Görevleri", Action = $"Görev hatırlatması kuyruğa alındı ({key})" });
        try { await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); }
        catch { db.ChangeTracker.Clear(); throw; }
    }

    public async Task ManageAsync(Guid taskId, FieldTaskCommand input, CancellationToken ct = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            var (id, actor) = await registry.ScopeAsync(ct);
            var task = await LoadAsync(id, taskId, ct);
            await registry.EnsureOperationScopeAsync(id, task.OperationId, ct);
            if (await ReplayAsync(task, actor, input, ct)) return;
            if (input.State == FieldTaskState.Assigned && task.State is FieldTaskState.Draft or FieldTaskState.Assigned)
            {
                var grant = await db.Set<FieldStaffGrant>().AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == id && x.Id == input.GrantId &&
                    x.OperationId == task.OperationId && x.SiteId == task.SiteId && x.VerifiedAtUtc != null && x.RevokedAtUtc == null, ct)
                    ?? throw new InvalidOperationException("Doğrulanmış saha personeli gerekli.");
                if (!await Verified(id, grant.ExpectedTelegramId).AnyAsync(x => x.Id == grant.Id, ct)) throw new InvalidOperationException("Personel etkin olmalıdır.");
                var team = await staff.TeamAsync(grant.FieldTeamId, ct);
                var load = await db.Set<OperationFieldTask>().CountAsync(x => x.TenantId == id && x.Id != task.Id && x.State != FieldTaskState.Approved
                    && x.State != FieldTaskState.Cancelled && db.Set<FieldStaffGrant>().Any(g => g.TenantId == id && g.Id == x.GrantId && g.FieldTeamId == team.Id), ct);
                if (load >= team.Capacity) throw new InvalidOperationException("Ekip görev kapasitesi dolu.");
                task.GrantId = grant.Id;
            }
            else if (input.State is FieldTaskState.Approved or FieldTaskState.NeedsCorrection && task.State == FieldTaskState.Submitted)
            {
                if (actor == task.CreatedBy || input.EvidenceId == null || !await db.EvidenceDocuments.AnyAsync(x => x.TenantId == id && x.Id == input.EvidenceId, ct))
                    throw new InvalidOperationException("Bağımsız inceleme ve arşiv belgesi gereklidir.");
            }
            else if (!(input.State == FieldTaskState.Cancelled && task.State is FieldTaskState.Draft or FieldTaskState.Assigned or FieldTaskState.Accepted
                && !string.IsNullOrWhiteSpace(input.Note))) throw new InvalidOperationException("Görev geçişi geçersiz.");
            if (input.State != FieldTaskState.Cancelled) await EnsureTargetAsync(task, ct);
            await ApplyAsync(task, actor, input, ct); await tx.CommitAsync(ct);
        }
        catch { db.ChangeTracker.Clear(); throw; }
    }

    public async Task RecordAsync(Guid tenantId, long signedId, Guid taskId, FieldTaskCommand input, CancellationToken ct = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            var task = await LoadAsync(tenantId, taskId, ct);
            var grant = await Verified(tenantId, signedId).AsNoTracking().SingleOrDefaultAsync(x =>
                x.Id == task.GrantId && x.OperationId == task.OperationId && x.SiteId == task.SiteId, ct) ?? throw new UnauthorizedAccessException();
            if (input.GrantId.HasValue || input.EvidenceId.HasValue || input.LatitudeE5.HasValue != input.LongitudeE5.HasValue ||
                (input.LatitudeE5.HasValue && task.LocationBasisId == null) || input.LatitudeE5 is < -9000000 or > 9000000 || input.LongitudeE5 is < -18000000 or > 18000000) throw new InvalidOperationException("Saha komutu geçersiz.");
            if (await ReplayAsync(task, grant.StaffId, input, ct)) return;
            if (!((task.State == FieldTaskState.Assigned && input.State == FieldTaskState.Accepted)
                || (task.State == FieldTaskState.Accepted && input.State == FieldTaskState.Started)
                || (task.State is FieldTaskState.Started or FieldTaskState.NeedsCorrection && input.State == FieldTaskState.Submitted)))
                throw new InvalidOperationException("Görev geçişi geçersiz.");
            await EnsureTargetAsync(task, ct);
            await ApplyAsync(task, grant.StaffId, input, ct); await tx.CommitAsync(ct);
        }
        catch { db.ChangeTracker.Clear(); throw; }
    }

    private async Task EnsureTargetAsync(OperationFieldTask task, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        if (!await db.OperationSites.AnyAsync(s => s.TenantId == task.TenantId && s.Id == task.SiteId && s.Active, ct)
            || !await db.CampaignOperations.AnyAsync(o => o.TenantId == task.TenantId && o.Id == task.OperationId &&
                o.Status == CampaignOperationStatus.Active && o.StartUtc <= now && o.EndUtc > now &&
                (o.SeasonId == null || o.Season!.Status == CampaignSeasonStatus.Active && o.Season.StartUtc <= now && o.Season.EndUtc > now), ct))
            throw new InvalidOperationException("Açık kampanya dönemi ve etkin saha gereklidir.");
        if (task.WaterStageId.HasValue)
        {
            if (!await db.Set<WaterStage>().AnyAsync(s => s.TenantId == task.TenantId && s.Id == task.WaterStageId && s.ApprovedAtUtc == null &&
                db.Set<WaterProject>().Any(w => w.TenantId == task.TenantId && w.Id == s.WaterProjectId && w.Status == WaterProjectStatus.Approved)
                && (s.PrerequisiteId == null || db.Set<WaterStage>().Any(p => p.TenantId == task.TenantId && p.Id == s.PrerequisiteId && p.ApprovedAtUtc != null)), ct))
                throw new InvalidOperationException("Önceki aşama veya proje onayı gerekli.");
            return;
        }
        var placements = await ShareLifecycle.TaskPlacementsAsync(db, task, ct);
        if (placements.Count == 0) throw new InvalidOperationException("Plan veya sicil inceleme gerektiriyor.");
        var eligible = await ShareLifecycle.EligibleIdsAsync(db, task.TenantId, task.OperationId, now, ct, placements.Keys.ToArray());
        if (eligible.Count != placements.Count)
            throw new InvalidOperationException("Hisse, ödeme, rezervasyon veya vekâlet güncel değil.");
    }

    private async Task<OperationFieldTask> LoadAsync(Guid id, Guid key, CancellationToken ct)
    {
        var task = await db.Set<OperationFieldTask>().SingleOrDefaultAsync(x => x.TenantId == id && x.Id == key, ct) ?? throw new KeyNotFoundException();
        await db.Entry(task).ReloadAsync(ct);
        return task;
    }

    private async Task<bool> ReplayAsync(OperationFieldTask task, Guid actor, FieldTaskCommand input, CancellationToken ct)
    {
        if (input.CommandId == Guid.Empty || (input.Note?.Length ?? 0) > 500 || (input.ClientUtc.HasValue && input.ClientUtc.Value.Kind != DateTimeKind.Utc))
            throw new InvalidOperationException("Geçersiz saha kaydı.");
        var prior = await db.Set<OperationTaskEvent>().AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == task.TenantId && x.Id == input.CommandId, ct);
        if (prior != null)
        {
            if (prior.TaskId == task.Id && prior.ActorId == actor && prior.State == input.State && prior.InputRevision == input.Revision
                && (input.State != FieldTaskState.Assigned || prior.GrantId == input.GrantId) && prior.EvidenceId == input.EvidenceId
                && prior.LatitudeE5 == input.LatitudeE5 && prior.LongitudeE5 == input.LongitudeE5 && prior.Note == (input.Note?.Trim() ?? "")) return true;
            throw new InvalidOperationException("İşlem referansı kullanılmış.");
        }
        if (task.Revision != input.Revision) throw new InvalidOperationException("Görev güncellenmiş.");
        return false;
    }

    private async Task ApplyAsync(OperationFieldTask task, Guid actor, FieldTaskCommand input, CancellationToken ct)
    {
        if (input.State == FieldTaskState.Approved && task.WaterStageId.HasValue)
        {
            var stage = await db.Set<WaterStage>().SingleAsync(x => x.TenantId == task.TenantId && x.Id == task.WaterStageId, ct);
            var project = await db.Set<WaterProject>().SingleAsync(x => x.TenantId == task.TenantId && x.Id == stage.WaterProjectId, ct);
            var erp = await db.ProjectEvents.SingleAsync(x => x.TenantId == task.TenantId && x.Id == project.ProjectEventId, ct);
            erp.ProgressPct = stage.Weight + await db.Set<WaterStage>().Where(x => x.TenantId == task.TenantId && x.WaterProjectId == project.Id
                && x.Id != stage.Id && x.ApprovedAtUtc != null).SumAsync(x => x.Weight, ct);
            stage.ApprovedAtUtc = DateTime.UtcNow; project.Revision = Guid.NewGuid();
        }
        AddEvent(task, actor, input);
        task.State = input.State; task.Revision = Guid.NewGuid();
        if (task.State is FieldTaskState.Assigned or FieldTaskState.Approved or FieldTaskState.NeedsCorrection)
            OperationOutbox.Append(db, task.TenantId, actor, task.Id, task.Revision,
                task.State == FieldTaskState.Assigned ? OperationEventKind.FieldTaskAssigned : OperationEventKind.FieldTaskReviewed);
        await db.SaveChangesAsync(ct);
    }

    private void AddEvent(OperationFieldTask task, Guid actor, FieldTaskCommand input)
    {
        db.Add(new OperationTaskEvent { Id = input.CommandId, Code = $"TE-{input.CommandId:N}", TenantId = task.TenantId, TaskId = task.Id, GrantId = task.GrantId,
            ActorId = actor, InputRevision = input.Revision, State = input.State, EvidenceId = input.EvidenceId, Note = input.Note?.Trim() ?? "", ClientUtc = input.ClientUtc, LatitudeE5 = input.LatitudeE5, LongitudeE5 = input.LongitudeE5 });
        db.AuditLogs.Add(new AuditLogEntry { TenantId = task.TenantId, Code = $"AUD-{Guid.NewGuid():N}", Actor = actor.ToString(),
            ModuleLabel = "Saha Görevleri", Action = $"Görev {input.State} ({task.Id})" });
    }
}
