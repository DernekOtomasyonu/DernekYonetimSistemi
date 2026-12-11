using System.Data;
using Dernek.Data.Persistence;
using Dernek.Data.Tenancy;
using Dernek.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Dernek.Business.Services;

public sealed record AllocationPlanInput(Guid CommandId, Guid OperationId);
public sealed record PlanReversal(Guid Revision, Guid EvidenceId, string Reason);
public sealed record AllocationEdit(Guid Revision, Guid SlotId, string Reason);
public sealed record AllocationPreview(CampaignAllocationPlan Plan, int Proposed, int Issues);
public sealed record AllocationRow(Guid Id, string ShareCode, string? AnimalTag, int? SlotNumber, string? Issue);
public sealed record AllocationSlotOption(Guid Id, string Tag, int Number);
public sealed record AllocationPage(AllocationPreview Summary, List<AllocationRow> Items);

public sealed class CampaignAllocationService(DernekDbContext db, CampaignAnimalService registry, ITenantContext tenant, ICurrentUserContext user)
{
    private sealed record Candidate(Guid Id, Guid Revision, Guid ProductId, Guid? RuleId, bool Eligible);
    private sealed record FreeSlot(Guid Id, Guid AnimalRevision, Guid ProductId, Guid RuleId);

    private async Task<(Guid Id, Guid Actor)> ScopeAsync(Guid operation, CancellationToken ct)
    {
        var scope = await registry.ScopeAsync(ct);
        await registry.EnsureOperationScopeAsync(scope.TenantId, operation, ct);
        return scope;
    }

    private async Task<(List<Candidate> Shares, List<FreeSlot> Slots)> InputsAsync(Guid id, Guid operation, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        if (!await db.CampaignOperations.AnyAsync(x => x.TenantId == id && x.Id == operation && x.AidKind == CampaignAidKind.Qurbani
            && x.Status == CampaignOperationStatus.Active && x.StartUtc <= now && now < x.EndUtc
            && (x.SeasonId == null || (x.Season!.Status == CampaignSeasonStatus.Active && x.Season.StartUtc <= now && now < x.Season.EndUtc)), ct))
            throw new InvalidOperationException("Etkin kampanya ve açık dönem gereklidir.");
        var current = db.Set<CampaignAllocationItem>().Where(x => x.TenantId == id && x.Committed);
        var shares = await db.CampaignShares.AsNoTracking().Where(x => x.TenantId == id && x.Order.OperationId == operation
            && x.Status != CampaignShareStatus.Cancelled && !current.Any(a => a.ShareId == x.Id))
            .OrderBy(x => x.Order.CreatedAtUtc).ThenBy(x => x.OrderId).ThenBy(x => x.OrderLineId).ThenBy(x => x.UnitNumber)
            .Select(x => new Candidate(x.Id, x.Revision, x.OrderLine.ProductId, x.OrderLine.SpeciesRuleId,
                x.Status == CampaignShareStatus.Eligible && x.Order.Status == CampaignOrderStatus.Settled && x.Order.FundingIssue == null
                && x.ActiveProxy != null && x.ActiveProxy.Status == ProxyAuthorizationStatus.Verified
                && x.ActiveProxy.GrantedAtUtc <= now && (x.ActiveProxy.ValidUntilUtc == null || x.ActiveProxy.ValidUntilUtc > now)
                && x.OrderLine.Product.Enabled && x.OrderLine.SpeciesRuleId == x.OrderLine.Product.SpeciesRuleId
                && x.OrderLine.SpeciesRule != null && x.OrderLine.SpeciesRule.Status == SpeciesRuleStatus.Approved
                && x.OrderLine.RuleCapacitySnapshot == x.OrderLine.SpeciesRule.CapacityUnitsPerRecord
                && db.CapacityReservations.Any(r => r.TenantId == id && r.OrderLineId == x.OrderLineId && r.Status == CapacityReservationStatus.Converted)))
            .ToListAsync(ct);
        var slots = await (from slot in db.Set<CampaignAnimalSlot>().AsNoTracking()
            join animal in db.CampaignAnimals on new { slot.TenantId, Id = slot.AnimalId } equals new { animal.TenantId, animal.Id }
            where slot.TenantId == id && animal.OperationId == operation && animal.ApprovedBy != null && !animal.Unavailable
                && db.OperationSites.Any(s => s.TenantId == id && s.Id == animal.SiteId && s.Active)
                && db.Set<CampaignGroupMember>().Any(m => m.TenantId == id && m.AnimalId == animal.Id && m.Active)
                && !current.Any(a => a.SlotId == slot.Id)
            orderby animal.SiteId, animal.Tag, animal.Id, slot.Number
            select new FreeSlot(slot.Id, animal.Revision, animal.ProductId, animal.SpeciesRuleId)).ToListAsync(ct);
        return (shares, slots);
    }

    public async Task<Guid> CreateAsync(AllocationPlanInput input, CancellationToken ct = default)
    {
        if (input.CommandId == Guid.Empty) throw new InvalidOperationException("İşlem referansı gerekli.");
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            var (id, actor) = await ScopeAsync(input.OperationId, ct);
            var plans = db.Set<CampaignAllocationPlan>();
            var previous = await plans.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == id && x.Id == input.CommandId, ct);
            if (previous != null)
            {
                if (previous.OperationId == input.OperationId && previous.CreatedBy == actor) return previous.Id;
                throw new InvalidOperationException("İşlem referansı kullanılmış.");
            }
            var (shares, slots) = await InputsAsync(id, input.OperationId, ct);
            if (shares.Count == 0) throw new InvalidOperationException("Planlanacak hisse bulunamadı.");
            var available = slots.GroupBy(x => (x.ProductId, (Guid?)x.RuleId)).ToDictionary(g => g.Key, g => new Queue<FreeSlot>(g));
            var plan = new CampaignAllocationPlan { Id = input.CommandId, TenantId = id, Code = $"PL-{input.CommandId:N}",
                CreatedBy = actor, OperationId = input.OperationId };
            plans.Add(plan);
            foreach (var share in shares)
            {
                FreeSlot? slot = null;
                if (share.Eligible && available.TryGetValue((share.ProductId, share.RuleId), out var queue)) queue.TryDequeue(out slot);
                db.Add(new CampaignAllocationItem { TenantId = id, Code = $"PI-{Guid.NewGuid():N}", PlanId = plan.Id, OperationId = plan.OperationId,
                    ShareId = share.Id, ShareRevision = share.Revision, SlotId = slot?.Id, AnimalRevision = slot?.AnimalRevision,
                    Issue = !share.Eligible ? "SHARE_INELIGIBLE" : slot == null ? "NO_COMPATIBLE_SLOT" : null });
            }
            await SaveAsync(plan.Id, "Eşleştirme taslağı oluşturuldu", ct);
            await tx.CommitAsync(ct);
            return plan.Id;
        }
        catch { db.ChangeTracker.Clear(); throw; }
    }

    private IQueryable<AllocationPreview> Summaries(Guid tenantId, Guid? operation = null, Guid? key = null) =>
        db.Set<CampaignAllocationPlan>().AsNoTracking().Where(p => p.TenantId == tenantId && (operation == null || p.OperationId == operation) && (key == null || p.Id == key))
            .OrderByDescending(p => p.CreatedAtUtc).Select(p => new AllocationPreview(p,
                db.Set<CampaignAllocationItem>().Count(x => x.TenantId == tenantId && x.PlanId == p.Id && x.Issue == null),
                db.Set<CampaignAllocationItem>().Count(x => x.TenantId == tenantId && x.PlanId == p.Id && x.Issue != null)));

    public async Task<List<AllocationPreview>> ListAsync(Guid operation, CancellationToken ct = default)
    {
        var (id, _) = await ScopeAsync(operation, ct);
        return await Summaries(id, operation).ToListAsync(ct);
    }

    private async Task<(CampaignAllocationPlan Plan, Guid Actor)> FindAsync(Guid key, CancellationToken ct)
    {
        var (id, actor) = await registry.ScopeAsync(ct);
        var plan = await db.Set<CampaignAllocationPlan>().SingleOrDefaultAsync(x => x.TenantId == id && x.Id == key, ct) ?? throw new KeyNotFoundException();
        await registry.EnsureOperationScopeAsync(id, plan.OperationId, ct);
        await db.Entry(plan).ReloadAsync(ct);
        return (plan, actor);
    }

    public async Task<AllocationPage> GetAsync(Guid key, int offset = 0, CancellationToken ct = default)
    {
        var (plan, _) = await FindAsync(key, ct);
        var summary = await Summaries(plan.TenantId, key: key).SingleAsync(ct);
        var items = await (from item in db.Set<CampaignAllocationItem>().AsNoTracking()
            join share in db.CampaignShares on new { item.TenantId, Id = item.ShareId } equals new { share.TenantId, share.Id }
            join slot in db.Set<CampaignAnimalSlot>() on new { item.TenantId, Id = item.SlotId } equals new { slot.TenantId, Id = (Guid?)slot.Id } into slotRows
            from slot in slotRows.DefaultIfEmpty()
            join animal in db.CampaignAnimals on new { item.TenantId, Id = (Guid?)slot.AnimalId } equals new { animal.TenantId, Id = (Guid?)animal.Id } into animalRows
            from animal in animalRows.DefaultIfEmpty()
            where item.TenantId == plan.TenantId && item.PlanId == key
            orderby item.Issue == null, item.ShareId
            select new AllocationRow(item.Id, share.Code, animal == null ? null : animal.Tag, slot == null ? null : (int?)slot.Number, item.Issue))
            .Skip(Math.Max(0, offset)).Take(100).ToListAsync(ct);
        return new(summary, items);
    }

    public async Task<List<AllocationSlotOption>> SlotOptionsAsync(Guid key, Guid itemId, CancellationToken ct = default)
    {
        var (plan, _) = await FindAsync(key, ct);
        var id = plan.TenantId;
        var share = await (from item in db.Set<CampaignAllocationItem>()
            join unit in db.CampaignShares on new { item.TenantId, Id = item.ShareId } equals new { unit.TenantId, unit.Id }
            where item.TenantId == id && item.PlanId == key && item.Id == itemId
            select new { unit.OrderLine.ProductId, unit.OrderLine.SpeciesRuleId }).SingleOrDefaultAsync(ct) ?? throw new KeyNotFoundException();
        return await (from slot in db.Set<CampaignAnimalSlot>()
            join animal in db.CampaignAnimals on new { slot.TenantId, Id = slot.AnimalId } equals new { animal.TenantId, animal.Id }
            where animal.TenantId == id && animal.OperationId == plan.OperationId && !animal.Unavailable && animal.ApprovedBy != null
                && animal.ProductId == share.ProductId && animal.SpeciesRuleId == share.SpeciesRuleId
                && db.Set<CampaignGroupMember>().Any(m => m.TenantId == id && m.AnimalId == animal.Id && m.Active)
                && !db.Set<CampaignAllocationItem>().Any(i => i.TenantId == id && i.SlotId == slot.Id && (i.Committed || (i.PlanId == key && i.Id != itemId)))
            orderby animal.Tag, slot.Number select new AllocationSlotOption(slot.Id, animal.Tag, slot.Number)).ToListAsync(ct);
    }

    public async Task EditAsync(Guid key, Guid itemId, AllocationEdit input, CancellationToken ct = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            var (plan, _) = await FindAsync(key, ct);
            var reason = input.Reason?.Trim() ?? "";
            if (plan.Status != AllocationPlanStatus.Draft || reason.Length is < 1 or > 500)
                throw new InvalidOperationException("Taslak ve gerekçe gereklidir.");
            var item = await db.Set<CampaignAllocationItem>().SingleOrDefaultAsync(x => x.TenantId == plan.TenantId && x.PlanId == key && x.Id == itemId, ct)
                ?? throw new KeyNotFoundException();
            if (item.SlotId == input.SlotId && item.EditReason == reason) return;
            if (plan.Revision != input.Revision) throw new InvalidOperationException("Plan değişmiş.");
            var (shares, slots) = await InputsAsync(plan.TenantId, plan.OperationId, ct);
            var share = shares.SingleOrDefault(x => x.Id == item.ShareId && x.Eligible);
            var slot = slots.SingleOrDefault(x => x.Id == input.SlotId);
            if (share == null || slot == null || share.ProductId != slot.ProductId || share.RuleId != slot.RuleId)
                throw new InvalidOperationException("Hisse ve slot uyumlu olmalıdır.");
            item.SlotId = slot.Id; item.AnimalRevision = slot.AnimalRevision; item.ShareRevision = share.Revision;
            item.Issue = null; item.EditReason = reason;
            plan.Revision = Guid.NewGuid();
            await SaveAsync(key, "Plan satırı düzenlendi", ct);
            await tx.CommitAsync(ct);
        }
        catch { db.ChangeTracker.Clear(); throw; }
    }

    public async Task TransitionAsync(Guid key, Guid revision, AllocationPlanStatus target, CancellationToken ct = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            var (plan, actor) = await FindAsync(key, ct);
            if (plan.Status == target && (target == AllocationPlanStatus.Approved && plan.ApprovedBy == actor
                || target == AllocationPlanStatus.Committed && plan.CommittedBy == actor || target == AllocationPlanStatus.Cancelled)) return;
            if (plan.Revision != revision) throw new InvalidOperationException("Plan sürümü değişmiş.");
            if (target == AllocationPlanStatus.Cancelled && plan.Status is AllocationPlanStatus.Draft or AllocationPlanStatus.Approved)
                plan.Status = target;
            else
            {
                if (!(target == AllocationPlanStatus.Approved && plan.Status == AllocationPlanStatus.Draft && plan.CreatedBy != actor
                    || target == AllocationPlanStatus.Committed && plan.Status == AllocationPlanStatus.Approved))
                    throw new InvalidOperationException("Plan geçişi veya bağımsız onay geçersiz.");
                var (shares, slots) = await InputsAsync(plan.TenantId, plan.OperationId, ct);
                var eligible = shares.Where(x => x.Eligible).ToDictionary(x => x.Id);
                var available = slots.ToDictionary(x => x.Id);
                var proposed = db.Set<CampaignAllocationItem>().Where(x => x.TenantId == plan.TenantId && x.PlanId == key && x.Issue == null);
                var matched = await proposed.AsNoTracking().Select(x => new { x.ShareId, x.ShareRevision, x.SlotId, x.AnimalRevision }).ToListAsync(ct);
                if (matched.Count == 0) throw new InvalidOperationException("Eşleşmiş hisse bulunamadı.");
                foreach (var item in matched)
                {
                    if (!eligible.TryGetValue(item.ShareId, out var share) || item.ShareRevision != share.Revision || item.SlotId == null
                        || !available.TryGetValue(item.SlotId.Value, out var slot) || item.AnimalRevision != slot.AnimalRevision
                        || share.ProductId != slot.ProductId || share.RuleId != slot.RuleId)
                        throw new InvalidOperationException("Eşleşme güncelliğini yitirdi. Yeni taslak hazırlayın.");
                }
                if (target == AllocationPlanStatus.Approved) { plan.ApprovedBy = actor; plan.ApprovedAtUtc = DateTime.UtcNow; }
                else
                {
                    var changed = await proposed.Where(x => !x.Committed).ExecuteUpdateAsync(s => s.SetProperty(x => x.Committed, true), ct);
                    if (changed != matched.Count) throw new InvalidOperationException("Plan satırları değişmiş.");
                    plan.CommittedBy = actor; plan.CommittedAtUtc = DateTime.UtcNow;
                }
                plan.Status = target;
            }
            plan.Revision = Guid.NewGuid();
            await SaveAsync(key, $"Plan durumu {target}", ct);
            await tx.CommitAsync(ct);
        }
        catch { db.ChangeTracker.Clear(); throw; }
    }

    public async Task RequestReversalAsync(Guid key, PlanReversal input, CancellationToken ct = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var (plan, actor) = await FindAsync(key, ct);
        var reason = input.Reason?.Trim() ?? "";
        if (plan.Status == AllocationPlanStatus.ReversalRequested && plan.ReversalRequestedBy == actor
            && plan.ReversalEvidenceId == input.EvidenceId && plan.ReversalReason == reason) return;
        if (plan.Status != AllocationPlanStatus.Committed || plan.Revision != input.Revision || reason.Length is < 1 or > 500
            || !await db.EvidenceDocuments.AnyAsync(x => x.TenantId == plan.TenantId && x.Id == input.EvidenceId, ct))
            throw new InvalidOperationException("Güncel kesinleşmiş plan, gerekçe ve arşiv belgesi gereklidir.");
        if (await db.Set<OperationFieldTask>().AnyAsync(x => x.TenantId == plan.TenantId && x.PlanId == key && x.State != FieldTaskState.Cancelled, ct))
            throw new InvalidOperationException("Saha görevi bulunan plan için önce görev durumu incelenmelidir.");
        plan.Status = AllocationPlanStatus.ReversalRequested;
        plan.ReversalRequestedAtUtc = DateTime.UtcNow;
        plan.ReversalRequestedBy = actor;
        plan.ReversalReason = reason;
        plan.ReversalEvidenceId = input.EvidenceId;
        plan.Revision = Guid.NewGuid();
        try { await SaveAsync(key, "Plan geri alma talebi kaydedildi", ct); await tx.CommitAsync(ct); }
        catch { db.ChangeTracker.Clear(); throw; }
    }

    public async Task ConfirmReversalAsync(Guid key, Guid revision, CancellationToken ct = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            var (plan, actor) = await FindAsync(key, ct);
            if (plan.Status == AllocationPlanStatus.Reversed && plan.ReversedBy == actor) return;
            if (plan.Status != AllocationPlanStatus.ReversalRequested || plan.Revision != revision || plan.ReversalRequestedBy == actor)
                throw new InvalidOperationException("Güncel talep ve bağımsız onay gereklidir.");
            if (await db.Set<OperationFieldTask>().AnyAsync(x => x.TenantId == plan.TenantId && x.PlanId == key && x.State != FieldTaskState.Cancelled, ct))
                throw new InvalidOperationException("Saha görevi bulunan plan geri alınamaz.");
            await db.Set<CampaignAllocationItem>().Where(x => x.TenantId == plan.TenantId && x.PlanId == key && x.Committed)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.Committed, false), ct);
            plan.Status = AllocationPlanStatus.Reversed;
            plan.ReversedBy = actor; plan.ReversedAtUtc = DateTime.UtcNow; plan.Revision = Guid.NewGuid();
            await SaveAsync(key, "Eşleşmeler yeniden planlamaya açıldı", ct);
            await tx.CommitAsync(ct);
        }
        catch { db.ChangeTracker.Clear(); throw; }
    }

    private async Task SaveAsync(Guid plan, string action, CancellationToken ct)
    {
        AuditHelper.Append(db, tenant, user, $"{action} ({plan})", "Kampanya Yönetimi");
        await db.SaveChangesAsync(ct);
    }
}
