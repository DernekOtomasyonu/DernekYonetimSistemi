using Dernek.Data.Persistence;
using Dernek.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Dernek.Business.Services;

internal static class ShareLifecycle
{
    internal sealed class Placement
    {
        public Guid ShareId { get; init; }
        public Guid OperationId { get; init; }
        public Guid PlanId { get; init; }
        public Guid AnimalId { get; init; }
        public string Tag { get; init; } = "";
        public int Number { get; init; }
    }

    // Yönetim, saha ve bağışçı aynı kesinleşmiş satırları kullanır.
    private static IQueryable<CampaignAllocationItem> CommittedItems(DernekDbContext db, Guid tenantId) =>
        db.Set<CampaignAllocationItem>().AsNoTracking().Where(item => item.TenantId == tenantId && item.Committed &&
            item.SlotId != null && db.Set<CampaignAllocationPlan>().Any(plan => plan.TenantId == tenantId &&
                plan.Id == item.PlanId && plan.OperationId == item.OperationId && plan.Status == AllocationPlanStatus.Committed));

    private sealed record AnimalPosition
    {
        public Guid SlotId { get; init; }
        public Guid SiteId { get; init; }
        public bool Unavailable { get; init; }
        public Guid OperationId { get; init; }
        public Guid AnimalId { get; init; }
        public string Tag { get; init; } = "";
        public int Number { get; init; }
    }

    private static IQueryable<AnimalPosition> Positions(DernekDbContext db, Guid tenantId) =>
        from slot in db.Set<CampaignAnimalSlot>().AsNoTracking()
        join animal in db.CampaignAnimals on new { slot.TenantId, Id = slot.AnimalId } equals new { animal.TenantId, animal.Id }
        where slot.TenantId == tenantId && animal.TenantId == tenantId
        select new AnimalPosition { SlotId = slot.Id, OperationId = animal.OperationId, AnimalId = animal.Id,
            SiteId = animal.SiteId, Unavailable = animal.Unavailable, Tag = animal.Tag, Number = slot.Number };

    public static IQueryable<Placement> Placements(DernekDbContext db, Guid tenantId) =>
        from item in CommittedItems(db, tenantId)
        join position in Positions(db, tenantId) on new { item.OperationId, item.SlotId }
            equals new { position.OperationId, SlotId = (Guid?)position.SlotId }
        select new Placement { ShareId = item.ShareId, OperationId = item.OperationId, PlanId = item.PlanId,
            AnimalId = position.AnimalId, Tag = position.Tag, Number = position.Number };

    internal readonly record struct Target(Guid Plan, Guid Animal, Guid Site);
    internal static Task<Dictionary<Guid, Placement>> TaskPlacementsAsync(DernekDbContext db, OperationFieldTask task,
        CancellationToken ct) => task.PlanId is Guid plan && task.AnimalId is Guid animal
            ? PlacementIndexAsync(db, task.TenantId, task.OperationId, ct, [new(plan, animal, task.SiteId)])
            : throw new InvalidOperationException("Görevin hayvan ve plan bağlantısı eksik.");

    // Sicilde plan satırından, personel sorgusunda ise atanmış hayvanlardan başla. Tek transaction içinde çalışır.
    internal static async Task<Dictionary<Guid, Placement>> PlacementIndexAsync(DernekDbContext db, Guid tenantId,
        Guid operationId, CancellationToken ct, HashSet<Target>? targets = null)
    {
        var committed = CommittedItems(db, tenantId).Where(i => i.OperationId == operationId);
        var scoped = Positions(db, tenantId).Where(p => p.OperationId == operationId);
        Dictionary<Guid, AnimalPosition>? positions = null;
        if (targets != null)
        {
            if (targets.Count == 0) return [];
            var animals = targets.Select(t => t.Animal).Distinct().ToArray();
            var plans = targets.Select(t => t.Plan).Distinct().ToArray();
            positions = await scoped.Where(p => !p.Unavailable && animals.Contains(p.AnimalId))
                .ToDictionaryAsync(p => p.SlotId, ct);
            if (positions.Count == 0) return [];
            var selected = positions.Keys.ToArray();
            committed = committed.Where(i => plans.Contains(i.PlanId) && selected.Contains(i.SlotId!.Value));
        }
        var items = await committed.Select(i => new { i.ShareId, i.PlanId, SlotId = i.SlotId!.Value }).ToListAsync(ct);
        if (items.Count == 0) return [];
        if (positions == null)
        {
            var slots = items.Select(i => i.SlotId).ToArray();
            positions = await scoped.Where(p => slots.Contains(p.SlotId)).ToDictionaryAsync(p => p.SlotId, ct);
        }
        var result = new Dictionary<Guid, Placement>(items.Count);
        foreach (var item in items)
        {
            if (!positions.TryGetValue(item.SlotId, out var position))
                throw new InvalidOperationException("Kesinleşen hisseye ait hayvan veya sıra doğrulanamadı.");
            if (targets != null && !targets.Contains(new Target(item.PlanId, position.AnimalId, position.SiteId))) continue;
            result.Add(item.ShareId, new Placement { ShareId = item.ShareId, OperationId = operationId, PlanId = item.PlanId,
                AnimalId = position.AnimalId, Tag = position.Tag, Number = position.Number });
        }
        return result;
    }

    internal static IQueryable<FieldMediaShare> Published(DernekDbContext db, Guid id) =>
        db.Set<FieldMediaShare>().AsNoTracking().Where(link => link.TenantId == id &&
            db.CampaignShares.Any(s => s.TenantId == id && s.Id == link.ShareId &&
                s.Order.Status == CampaignOrderStatus.Settled && s.Order.FundingIssue == null) &&
            db.Set<FieldMedia>().Any(m => m.TenantId == id && m.Id == link.MediaId && m.State == FieldMediaState.Published &&
                db.Set<OperationFieldTask>().Any(t => t.TenantId == id && t.Id == m.TaskId && t.State == FieldTaskState.Approved)) &&
            db.Set<FieldMediaFile>().Any(f => f.TenantId == id && f.MediaId == link.MediaId));

    // Çağıran servis sorguyu üye veya yetkili bölge ile sınırlar.
    internal static async Task<List<DonorShareView>> DetailsAsync(DernekDbContext db, Guid id,
        IQueryable<CampaignShare> source, bool includeMedia, CancellationToken ct)
    {
        var published = Published(db, id).Where(m => includeMedia);
        var placements = ShareLifecycle.Placements(db, id);
        var now = DateTime.UtcNow;
        var shares = await (from s in source
            join match in placements on s.Id equals match.ShareId into matches
            from placement in matches.DefaultIfEmpty()
            where s.TenantId == id
            orderby s.Order.Code, s.OrderLine.ProductTitle, s.UnitNumber
            select new DonorShareView(s.Order.Code, s.UnitNumber, s.Status,
                published.Where(m => m.ShareId == s.Id).Select(m => m.MediaId).ToList(),
                placement.Tag, (int?)placement.Number, s.OrderId, s.Code, s.OrderLine.ProductTitle, s.OrderLine.UnitAmount,
                s.ActiveProxy != null && s.ActiveProxy.Status == ProxyAuthorizationStatus.Verified &&
                    s.ActiveProxy.GrantedAtUtc <= now && (s.ActiveProxy.ValidUntilUtc == null || s.ActiveProxy.ValidUntilUtc > now),
                db.Set<OperationFieldTask>().Where(t => t.TenantId == id && t.OperationId == placement.OperationId &&
                    t.PlanId == placement.PlanId && t.AnimalId == placement.AnimalId && t.State != FieldTaskState.Cancelled)
                    .Select(t => (FieldTaskState?)t.State).FirstOrDefault())).ToListAsync(ct);
        for (var i = 0; i < shares.Count; i++)
            if (shares[i].Status == CampaignShareStatus.Eligible && !shares[i].VerifiedProxy)
                shares[i] = shares[i] with { Status = CampaignShareStatus.Funded };
        return shares;
    }

    // Ödeme, ürün ve rezervasyon satır başına, vekâlet her bağımsız hisse için doğrulanır.
    private static IQueryable<CampaignOrderLine> EligibleLines(DernekDbContext db, Guid tenantId) =>
        db.CampaignOrderLines.AsNoTracking().Where(line => line.TenantId == tenantId &&
            line.Order.Status == CampaignOrderStatus.Settled && line.Order.FundingIssue == null &&
            !db.CampaignOrderRefunds.Any(r => r.TenantId == tenantId && r.Payment.OrderId == line.OrderId &&
                r.Status == OrderRefundStatus.Pending) &&
            line.Product.Enabled && line.SpeciesRuleId == line.Product.SpeciesRuleId &&
            line.SpeciesRule != null && line.SpeciesRule.Status == SpeciesRuleStatus.Approved &&
            line.RuleCapacitySnapshot == line.SpeciesRule.CapacityUnitsPerRecord &&
            db.CapacityReservations.Any(r => r.TenantId == tenantId && r.OrderLineId == line.Id &&
                r.Status == CapacityReservationStatus.Converted && r.Units == line.Quantity));

    private static IQueryable<CampaignShare> AuthorizedShares(DernekDbContext db, Guid tenantId, DateTime now) =>
        db.CampaignShares.AsNoTracking().Where(x => x.TenantId == tenantId && x.Status == CampaignShareStatus.Eligible &&
            x.ActiveProxy != null && x.ActiveProxy.Status == ProxyAuthorizationStatus.Verified && x.ActiveProxy.GrantedAtUtc <= now &&
            (x.ActiveProxy.ValidUntilUtc == null || x.ActiveProxy.ValidUntilUtc > now));

    public static async Task<HashSet<Guid>> EligibleIdsAsync(DernekDbContext db, Guid tenantId, Guid operation,
        DateTime now, CancellationToken ct, Guid[]? subset = null)
    {
        if (subset != null)
        {
            if (subset.Length == 0) return [];
            var candidates = await AuthorizedShares(db, tenantId, now).Where(s => subset.Contains(s.Id))
                .Select(s => new { s.Id, s.OrderLineId }).ToListAsync(ct);
            if (candidates.Count == 0) return [];
            var selectedLines = candidates.Select(s => s.OrderLineId).Distinct().ToArray();
            var valid = await EligibleLines(db, tenantId).Where(l => l.OperationId == operation && selectedLines.Contains(l.Id))
                .Select(l => l.Id).ToHashSetAsync(ct);
            return candidates.Where(s => valid.Contains(s.OrderLineId)).Select(s => s.Id).ToHashSet();
        }
        var lines = await EligibleLines(db, tenantId).Where(l => l.OperationId == operation).Select(l => l.Id).ToArrayAsync(ct);
        if (lines.Length == 0) return [];
        return await AuthorizedShares(db, tenantId, now).Where(s => lines.Contains(s.OrderLineId)).Select(s => s.Id).ToHashSetAsync(ct);
    }

    internal static async Task EnsureRefundableAsync(DernekDbContext db, Guid tenantId, Guid orderId, CancellationToken ct)
    {
        if (await db.Set<CampaignAllocationItem>().AnyAsync(item => item.TenantId == tenantId && item.Committed &&
            db.CampaignShares.Any(s => s.TenantId == tenantId && s.OrderId == orderId && s.Id == item.ShareId), ct))
            throw new InvalidOperationException("Kesinleşmiş saha dağıtımında iade açılamaz. Önce planın geri alınabilirliğini inceleyin.");
    }

    public static bool CanPrepare(IReadOnlyCollection<CampaignOrderLine> lines) =>
        lines.Count > 0 && lines.All(l => l.ProductKind == CampaignProductKind.FixedContribution) &&
        lines.Sum(l => (long)l.Quantity) <= 50000;

    public static void Prepare(DernekDbContext db, CampaignOrder order, IReadOnlyCollection<CampaignOrderLine> lines, Guid actor)
    {
        var change = Guid.NewGuid();
        foreach (var line in lines)
            for (var position = 1; position <= line.Quantity; position++)
            {
                var share = new CampaignShare { TenantId = order.TenantId, OrderId = order.Id, OrderLineId = line.Id,
                    Code = $"UNIT-{Guid.NewGuid():N}", UnitNumber = position };
                db.CampaignShares.Add(share);
                Change(db, share, CampaignShareStatus.Draft, actor, change, "Identity prepared", true);
            }
    }

    public static void Change(DernekDbContext db,CampaignShare share,CampaignShareStatus status,Guid actor,Guid changeId,string reason,bool initial=false)
    {
        if(!initial&&share.Status==status)return;
        db.CampaignShareEvents.Add(new(){TenantId=share.TenantId,Code=$"SHE-{Guid.NewGuid():N}",OrderId=share.OrderId,ShareId=share.Id,
            ChangeId=changeId,PreviousStatus=initial?null:share.Status,NewStatus=status,ActorId=actor,Reason=reason});
        share.Status=status;share.Revision=Guid.NewGuid();
    }
}
