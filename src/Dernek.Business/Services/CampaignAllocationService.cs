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
public sealed record AllocationRow(Guid Id, string ShareCode, string? AnimalTag, int? SlotNumber, string? Issue, string? GroupName = null, string? Donor = null, string? Grantor = null, int? DraftGroupNumber = null, string? Product = null);
public sealed record ShareRosterRow(Guid Id, Guid Revision, string Code, Guid DonorId, string Donor, string? Grantor, string Product,
    CampaignSpeciesKind? Species, string? Animal, int? Position, string? GroupName, bool FieldApproved, int PublishedMediaCount);
public sealed record AllocationSlotOption(Guid Id, string Tag, int Number, string? GroupName = null);
public sealed record AllocationPage(AllocationPreview Summary, List<AllocationRow> Items);

public sealed class CampaignAllocationService(DernekDbContext db, CampaignAnimalService registry, ITenantContext tenant, ICurrentUserContext user)
{
    private sealed record Candidate(Guid Id, Guid Revision, Guid ProductId, Guid? RuleId, int? Capacity, bool Eligible);
    private sealed record FreeSlot(Guid Id, Guid AnimalId, Guid AnimalRevision, Guid ProductId, Guid RuleId);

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
            .Select(x => new Candidate(x.Id, x.Revision, x.OrderLine.ProductId, x.OrderLine.SpeciesRuleId, x.OrderLine.RuleCapacitySnapshot,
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
                && !db.Set<CampaignGroupMember>().Any(m => m.TenantId == id && m.AnimalId == animal.Id &&
                    db.Set<CampaignAnimalGroup>().Any(g => g.TenantId == id && g.Id == m.GroupId && !g.Cancelled && g.ApprovedBy == null))
                && !current.Any(i => db.Set<CampaignAnimalSlot>().Any(s => s.TenantId == id && s.AnimalId == animal.Id && s.Id == i.SlotId))
            orderby animal.SiteId, animal.Tag, animal.Id, slot.Number
            select new FreeSlot(slot.Id, animal.Id, animal.Revision, animal.ProductId, animal.SpeciesRuleId)).ToListAsync(ct);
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
            var olderOrders = await db.CampaignOrders.Where(o => o.TenantId == id && o.OperationId == input.OperationId &&
                    o.Status != CampaignOrderStatus.Cancelled && !db.CampaignShares.Any(s => s.TenantId == id && s.OrderId == o.Id))
                .ToListAsync(ct);
            var olderIds = olderOrders.Select(o => o.Id).ToArray();
            var olderLines = await db.CampaignOrderLines.AsNoTracking().Where(l => l.TenantId == id && olderIds.Contains(l.OrderId)).ToListAsync(ct);
            var linesByOrder = olderLines.ToLookup(l => l.OrderId);
            var ordersToPrepare = olderOrders.Where(o => ShareLifecycle.CanPrepare(linesByOrder[o.Id].ToList())).ToList();
            if (ordersToPrepare.Count > 0)
            {
                foreach (var order in ordersToPrepare)
                {
                    ShareLifecycle.Prepare(db, order, linesByOrder[order.Id].ToList(), actor);
                    order.Revision = Guid.NewGuid();
                }
                await db.SaveChangesAsync(ct);
                (shares, slots) = await InputsAsync(id, input.OperationId, ct);
            }
            if (shares.Count == 0) throw new InvalidOperationException("Planlanacak hisse bulunamadı.");
            var plan = new CampaignAllocationPlan { Id = input.CommandId, TenantId = id, Code = $"PL-{input.CommandId:N}",
                CreatedBy = actor, OperationId = input.OperationId };
            plans.Add(plan);
            var groupNumber = 0;
            var items = new List<CampaignAllocationItem>();
            foreach (var product in shares.GroupBy(s => (s.ProductId, s.RuleId, s.Capacity)))
            {
                foreach (var members in product.Chunk(Math.Max(1, product.Key.Capacity ?? 1)))
                {
                    groupNumber++;
                    foreach (var share in members)
                        items.Add(new CampaignAllocationItem { TenantId = id, Code = $"PI-{Guid.NewGuid():N}", PlanId = plan.Id,
                            OperationId = plan.OperationId, ShareId = share.Id, ShareRevision = share.Revision, DraftGroupNumber = groupNumber,
                            Issue = "GROUP_PENDING" });
                }
            }
            AssignDraftGroups(items, shares, slots);
            db.AddRange(items);
            await SaveAsync(plan.Id, "Eşleştirme taslağı oluşturuldu", ct);
            await tx.CommitAsync(ct);
            return plan.Id;
        }
        catch { db.ChangeTracker.Clear(); throw; }
    }

    private static void AssignDraftGroups(List<CampaignAllocationItem> items, List<Candidate> shares, List<FreeSlot> slots)
    {
        var byShare = shares.ToDictionary(x => x.Id);
        var assignedSlots = items.Where(i => i.SlotId.HasValue).Select(i => i.SlotId!.Value).ToHashSet();
        var reservedAnimals = slots.Where(s => assignedSlots.Contains(s.Id)).Select(s => s.AnimalId).ToHashSet();
        var animals = slots.GroupBy(s => s.AnimalId).Select(g => g.ToArray()).ToList();
        foreach (var group in items.Where(i => i.DraftGroupNumber.HasValue).GroupBy(i => i.DraftGroupNumber).OrderBy(g => g.Key))
        {
            var members = group.ToArray();
            if (members.Any(i => i.SlotId.HasValue)) continue;
            var candidates = members.Select(i => byShare.GetValueOrDefault(i.ShareId)).ToArray();
            var ready = candidates.All(s => s?.Eligible == true);
            var first = candidates[0];
            var animal = ready ? animals.FirstOrDefault(a => !reservedAnimals.Contains(a[0].AnimalId) &&
                a[0].ProductId == first!.ProductId && a[0].RuleId == first.RuleId && a.Length >= members.Length) : null;
            if (animal != null) reservedAnimals.Add(animal[0].AnimalId);
            for (var i = 0; i < members.Length; i++)
            {
                var slot = animal?[i];
                var item = members[i];
                item.SlotId = slot?.Id;
                item.AnimalRevision = slot?.AnimalRevision;
                item.ShareRevision = candidates[i]?.Revision ?? item.ShareRevision;
                item.Issue = slot != null ? null : candidates[i] == null ? "SHARE_UNAVAILABLE" :
                    candidates[i]!.Eligible ? (ready ? "NO_COMPATIBLE_SLOT" : "GROUP_PENDING") : "SHARE_INELIGIBLE";
            }
        }
    }

    public async Task AssignAnimalsAsync(Guid key, Guid revision, CancellationToken ct = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            var (plan, _) = await FindAsync(key, ct);
            if (plan.Status != AllocationPlanStatus.Draft || plan.Revision != revision)
                throw new InvalidOperationException("Güncel grup taslağı gereklidir.");
            var (shares, slots) = await InputsAsync(plan.TenantId, plan.OperationId, ct);
            var items = await db.Set<CampaignAllocationItem>().Where(i => i.TenantId == plan.TenantId && i.PlanId == key)
                .ToListAsync(ct);
            var positions = shares.Select((share, index) => (share.Id, index)).ToDictionary(s => s.Id, s => s.index);
            items = items.OrderBy(i => positions.GetValueOrDefault(i.ShareId, int.MaxValue)).ToList();
            AssignDraftGroups(items, shares, slots);
            plan.Revision = Guid.NewGuid();
            await SaveAsync(key, "Taslak grupların küpe ataması güncellendi", ct);
            await tx.CommitAsync(ct);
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
        var groups = registry.ActiveGroups(plan.TenantId);
        var items = await (from item in db.Set<CampaignAllocationItem>().AsNoTracking()
            join share in db.CampaignShares on new { item.TenantId, Id = item.ShareId } equals new { share.TenantId, share.Id }
            join slot in db.Set<CampaignAnimalSlot>() on new { item.TenantId, Id = item.SlotId } equals new { slot.TenantId, Id = (Guid?)slot.Id } into slotRows
            from slot in slotRows.DefaultIfEmpty()
            join animal in db.CampaignAnimals on new { item.TenantId, Id = (Guid?)slot.AnimalId } equals new { animal.TenantId, Id = (Guid?)animal.Id } into animalRows
            from animal in animalRows.DefaultIfEmpty()
            where item.TenantId == plan.TenantId && item.PlanId == key
            orderby item.DraftGroupNumber, item.Issue != null, animal.Tag, slot.Number, item.ShareId
            select new AllocationRow(item.Id, share.Code, animal == null ? null : animal.Tag, slot == null ? null : (int?)slot.Number, item.Issue,
                groups.Where(g => g.OperationId == plan.OperationId && g.AnimalId == (Guid?)slot.AnimalId).Select(g => g.Name).FirstOrDefault(), share.Order.Donor.Name, share.ActiveProxy == null ? null : share.ActiveProxy!.GrantorReference, item.DraftGroupNumber, share.OrderLine.ProductTitle))
            .Skip(Math.Max(0, offset)).Take(100).ToListAsync(ct);
        return new(summary, items);
    }

    public async Task<List<ShareRosterRow>> RosterAsync(Guid operation, CancellationToken ct = default)
    {
        var (id, _) = await ScopeAsync(operation, ct);
        var groups = registry.ActiveGroups(id);
        var matches = from item in db.Set<CampaignAllocationItem>()
            join slot in db.Set<CampaignAnimalSlot>() on new { item.TenantId, Id = item.SlotId } equals new { slot.TenantId, Id = (Guid?)slot.Id }
            join animal in db.CampaignAnimals on new { slot.TenantId, Id = slot.AnimalId } equals new { animal.TenantId, animal.Id }
            where item.TenantId == id && item.OperationId == operation && item.Committed
            select new { item.ShareId, item.PlanId, AnimalId = animal.Id, animal.Tag, slot.Number };
        return await (from share in db.CampaignShares.AsNoTracking()
            join m in matches on share.Id equals m.ShareId into found
            from m in found.DefaultIfEmpty()
            where share.TenantId == id && share.Order.OperationId == operation && share.Status != CampaignShareStatus.Cancelled
            orderby m.Tag, m.Number, share.Order.Donor.Name, share.Id
            select new ShareRosterRow(share.Id, share.Revision, share.Code, share.Order.DonorId, share.Order.Donor.Name,
                share.ActiveProxy == null ? null : share.ActiveProxy.GrantorReference, share.OrderLine.ProductTitle,
                share.OrderLine.SpeciesRule == null ? null : share.OrderLine.SpeciesRule.Species, m.Tag, (int?)m.Number,
                groups.Where(g => g.OperationId == operation && g.AnimalId == m.AnimalId).Select(g => g.Name).FirstOrDefault(),
                db.Set<OperationFieldTask>().Any(t => t.TenantId == id && t.OperationId == operation && t.PlanId == m.PlanId && t.AnimalId == m.AnimalId && t.State == FieldTaskState.Approved),
                db.Set<FieldMediaShare>().Count(l => l.TenantId == id && l.ShareId == share.Id &&
                    db.Set<FieldMedia>().Any(v => v.TenantId == id && v.Id == l.MediaId && v.State == FieldMediaState.Published)))).ToListAsync(ct);
    }

    public async Task<List<AllocationSlotOption>> SlotOptionsAsync(Guid key, Guid itemId, CancellationToken ct = default)
    {
        var (plan, _) = await FindAsync(key, ct);
        var id = plan.TenantId;
        var share = await (from item in db.Set<CampaignAllocationItem>()
            join unit in db.CampaignShares on new { item.TenantId, Id = item.ShareId } equals new { unit.TenantId, unit.Id }
            where item.TenantId == id && item.PlanId == key && item.Id == itemId
            select new { unit.OrderLine.ProductId, unit.OrderLine.SpeciesRuleId }).SingleOrDefaultAsync(ct) ?? throw new KeyNotFoundException();
        var groups = registry.ActiveGroups(id);
        var (_, free) = await InputsAsync(id, plan.OperationId, ct);
        var freeIds = free.Select(f => f.Id).ToArray();
        return await (from slot in db.Set<CampaignAnimalSlot>()
            join animal in db.CampaignAnimals on new { slot.TenantId, Id = slot.AnimalId } equals new { animal.TenantId, animal.Id }
            where animal.TenantId == id && animal.OperationId == plan.OperationId && !animal.Unavailable && animal.ApprovedBy != null
                && freeIds.Contains(slot.Id) && animal.ProductId == share.ProductId && animal.SpeciesRuleId == share.SpeciesRuleId
                && !db.Set<CampaignAllocationItem>().Any(i => i.TenantId == id && i.SlotId == slot.Id && (i.Committed || (i.PlanId == key && i.Id != itemId)))
            orderby animal.Tag, slot.Number select new AllocationSlotOption(slot.Id, animal.Tag, slot.Number,
                groups.Where(g => g.AnimalId == animal.Id).Select(g => g.Name).FirstOrDefault() ?? animal.Tag)).ToListAsync(ct);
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
            if (item.DraftGroupNumber.HasValue) throw new InvalidOperationException("Bu taslakta küpe ataması grup olarak yapılır.");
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
                    var animalIds = matched.Select(i => available[i.SlotId!.Value].AnimalId).Distinct().ToArray();
                    await PrepareFieldGroupsAsync(plan, actor, animalIds, ct);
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

    private async Task PrepareFieldGroupsAsync(CampaignAllocationPlan plan, Guid actor, Guid[] animalIds, CancellationToken ct)
    {
        var tenantId = plan.TenantId;
        var animals = await db.CampaignAnimals.AsNoTracking().Where(a => a.TenantId == tenantId && a.OperationId == plan.OperationId &&
            animalIds.Contains(a.Id)).ToListAsync(ct);
        var grouped = await registry.ActiveGroups(tenantId).Where(m => m.OperationId == plan.OperationId && animalIds.Contains(m.AnimalId))
            .Select(m => m.AnimalId).ToHashSetAsync(ct);
        var due = await db.CampaignOperations.Where(o => o.TenantId == tenantId && o.Id == plan.OperationId).Select(o => o.EndUtc).SingleAsync(ct);
        foreach (var animal in animals)
        {
            if (!grouped.Contains(animal.Id))
            {
                var group = new CampaignAnimalGroup { TenantId = tenantId, OperationId = plan.OperationId, SiteId = animal.SiteId,
                    Name = animal.Tag, CreatedBy = plan.CreatedBy, ApprovedBy = plan.ApprovedBy, ApprovedAtUtc = plan.ApprovedAtUtc };
                group.Code = $"GR-{group.Id:N}";
                db.Add(group);
                db.Add(new CampaignGroupMember { TenantId = tenantId, OperationId = plan.OperationId, SiteId = animal.SiteId,
                    Code = $"GM-{Guid.NewGuid():N}", GroupId = group.Id, AnimalId = animal.Id, Active = true });
            }
            var task = new OperationFieldTask { TenantId = tenantId, OperationId = plan.OperationId, AnimalId = animal.Id,
                SiteId = animal.SiteId, PlanId = plan.Id, CreatedBy = actor, Title = $"Kurban kaydı · {animal.Tag}", DueUtc = due };
            task.Code = $"TASK-{task.Id:N}";
            db.Add(task);
            db.Add(new OperationTaskEvent { TenantId = tenantId, TaskId = task.Id, Code = $"TE-{Guid.NewGuid():N}", ActorId = actor,
                InputRevision = task.Revision, State = FieldTaskState.Draft, Note = "Kesinleşen ortaklık listesinden hazırlandı." });
        }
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
