using Dernek.Common.Enums;
using Dernek.Data.Persistence;
using Dernek.Data.Tenancy;
using Dernek.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Dernek.Business.Services;

public sealed record CampaignAnimalInput(Guid CommandId, Guid OperationId, Guid ProductId, Guid SpeciesRuleId,
    Guid SiteId, Guid EvidenceId, string Tag);

public sealed record AnimalApproval(Guid Revision, Guid EvidenceId);
public sealed record AnimalGroupInput(Guid CommandId, Guid OperationId, Guid SiteId, string Name, Guid[] AnimalIds);
public sealed record AnimalGroupRow(CampaignAnimalGroup Group, List<Guid> AnimalIds);

public sealed record RegistryCampaign(Guid Id, string Title, Guid? RegionId);
public sealed record RegistryOptions(List<CampaignProduct> Products, List<OperationSite> Sites, List<CampaignSpeciesRule> Rules);

public sealed record GroupOverview(Guid Id, string Name, Guid SiteId, bool Approved, bool Cancelled,
    int Animals, int UnavailableAnimals, int RecordedSlots);
public sealed record RegistrySeasonRow(Guid OperationId, string Title, int Animals, int ApprovedAnimals, int ActiveGroups);

public sealed partial class CampaignAnimalService(DernekDbContext db, ITenantContext tenant, ICurrentUserContext user)
{
    internal IQueryable<AnimalGroupMembership> ActiveGroups(Guid tenantId) =>
        from member in db.Set<CampaignGroupMember>()
        join groupRow in db.Set<CampaignAnimalGroup>() on new { member.TenantId, member.OperationId, Id = member.GroupId }
            equals new { groupRow.TenantId, groupRow.OperationId, groupRow.Id }
        where member.TenantId == tenantId && member.Active && !groupRow.Cancelled && groupRow.ApprovedBy != null
        select new AnimalGroupMembership { AnimalId = member.AnimalId, OperationId = member.OperationId, GroupId = groupRow.Id, Name = groupRow.Name };

    internal sealed class AnimalGroupMembership
    {
        public Guid AnimalId { get; init; }
        public Guid OperationId { get; init; }
        public Guid GroupId { get; init; }
        public string Name { get; init; } = "";
    }

    internal async Task<(Guid TenantId, Guid ActorId)> ScopeAsync(CancellationToken ct, bool allowReviewer = false)
    {
        var id = tenant.TenantId ?? throw new UnauthorizedAccessException();
        var actor = user.UserId ?? throw new UnauthorizedAccessException();
        if (!await db.Users.AsNoTracking().AnyAsync(x => x.Id == actor && x.TenantId == id
            && x.IsActive && x.Role == UserRole.TenantAdmin, ct)
            || await db.TenantAccessProfiles.AsNoTracking().AnyAsync(x => x.TenantId == id && x.UserId == actor && x.RegistryRegionId == null && (!allowReviewer || x.AnimalReviewMandateId == null), ct))
            throw new UnauthorizedAccessException();
        if (!await db.Tenants.AnyAsync(x => x.Id == id && x.Status == TenantStatus.Active, ct))
            throw new UnauthorizedAccessException();
        return (id, actor);
    }

    internal async Task EnsureOperationScopeAsync(Guid tenantId, Guid operationId, CancellationToken ct)
    {
        var allowedRegion = await db.TenantAccessProfiles.AsNoTracking().Where(x => x.TenantId == tenantId
            && x.UserId == user.UserId).Select(x => x.RegistryRegionId).SingleOrDefaultAsync(ct);
        if (!await db.CampaignOperations.AsNoTracking().AnyAsync(x => x.TenantId == tenantId && x.Id == operationId
            && (allowedRegion == null || x.RegionId == allowedRegion), ct)) throw new KeyNotFoundException();
    }

    public async Task<List<RegistryCampaign>> CampaignsAsync(CancellationToken ct = default, bool includeWater = false, bool openOnly = false)
    {
        var (id, actor) = await ScopeAsync(ct, allowReviewer: true);
        var region = await db.TenantAccessProfiles.AsNoTracking().Where(x => x.TenantId == id && x.UserId == actor)
            .Select(x => x.RegistryRegionId).SingleOrDefaultAsync(ct);
        var now = DateTime.UtcNow;
        return await db.CampaignOperations.AsNoTracking().Where(x => x.TenantId == id && (x.AidKind == CampaignAidKind.Qurbani || (includeWater && x.AidKind == CampaignAidKind.WaterWell))
            && x.Status == CampaignOperationStatus.Active && (region == null || x.RegionId == region)
            && (!openOnly || (x.StartUtc <= now && now < x.EndUtc &&
                (x.SeasonId == null || (x.Season!.Status == CampaignSeasonStatus.Active && x.Season.StartUtc <= now && now < x.Season.EndUtc)))))
            .OrderBy(x => x.Campaign.Title).Select(x => new RegistryCampaign(x.Id, x.Campaign.Title, x.RegionId)).ToListAsync(ct);
    }

    public async Task<RegistryOptions> OptionsAsync(Guid operationId, CancellationToken ct = default)
    {
        var (id, _) = await ScopeAsync(ct, allowReviewer: true);
        await EnsureOperationScopeAsync(id, operationId, ct);
        var products = await db.CampaignProducts.AsNoTracking().Where(x => x.TenantId == id && x.OperationId == operationId).ToListAsync(ct);
        var sites = await db.OperationSites.AsNoTracking().Where(x => x.TenantId == id && db.CampaignOperations.Any(op =>
            op.TenantId == id && op.Id == operationId && op.RegionId == x.RegionId)).ToListAsync(ct);
        var ruleIds = products.Where(x => x.SpeciesRuleId.HasValue).Select(x => x.SpeciesRuleId!.Value).Distinct().ToArray();
        var rules = await db.CampaignSpeciesRules.AsNoTracking().Where(x => x.TenantId == id && ruleIds.Contains(x.Id)).ToListAsync(ct);
        return new(products, sites, rules);
    }

    public async Task<List<CampaignAnimal>> ListAsync(Guid operationId, CancellationToken ct = default)
    {
        var (id, _) = await ScopeAsync(ct, allowReviewer: true);
        await EnsureOperationScopeAsync(id, operationId, ct);
        return await db.CampaignAnimals.AsNoTracking().Where(x => x.TenantId == id && x.OperationId == operationId)
            .OrderBy(x => x.Tag).ToListAsync(ct);
    }

    public async Task<Guid> CreateAsync(CampaignAnimalInput input, CancellationToken ct = default)
    {
        var (id, actor) = await ScopeAsync(ct);
        await EnsureOperationScopeAsync(id, input.OperationId, ct);
        var tag = input.Tag?.Trim().ToUpperInvariant() ?? "";
        if (input.CommandId == Guid.Empty || tag.Length is < 1 or > 120)
            throw new InvalidOperationException("Geçerli kayıt referansı giriniz.");
        var creationHash = Fingerprint(input with { Tag = tag });
        var prior = await db.CampaignAnimals.AsNoTracking()
            .SingleOrDefaultAsync(x => x.TenantId == id && x.Id == input.CommandId, ct);
        if (prior != null)
        {
            if (prior.CreatedBy == actor && prior.CreationHash == creationHash) return prior.Id;
            if (prior.CreationHash == null && prior.CreatedBy == actor && prior.OperationId == input.OperationId && prior.ProductId == input.ProductId
                && prior.SpeciesRuleId == input.SpeciesRuleId && prior.SiteId == input.SiteId
                && prior.EvidenceId == input.EvidenceId && prior.Tag == tag)
                return prior.Id;
            throw new InvalidOperationException("İşlem referansı kullanılmış.");
        }
        var region = await db.CampaignProducts.Where(x => x.TenantId == id && x.Id == input.ProductId
            && x.Enabled && x.OperationId == input.OperationId && x.Operation.AidKind == CampaignAidKind.Qurbani
            && x.Operation.Status == CampaignOperationStatus.Active && x.SpeciesRuleId == input.SpeciesRuleId
            && x.SpeciesRule!.Status == SpeciesRuleStatus.Approved).Select(x => x.Operation.RegionId).SingleOrDefaultAsync(ct);
        if (!region.HasValue || !await db.OperationSites.AnyAsync(x => x.TenantId == id && x.Id == input.SiteId
            && x.Active && x.RegionId == region.Value, ct)
            || !await db.EvidenceDocuments.AnyAsync(x => x.TenantId == id && x.Id == input.EvidenceId, ct))
            throw new KeyNotFoundException();

        db.CampaignAnimals.Add(new CampaignAnimal
        {
            Id = input.CommandId, TenantId = id, CreationHash = creationHash, Code = $"AN-{input.CommandId:N}", CreatedBy = actor,
            OperationId = input.OperationId, ProductId = input.ProductId, SpeciesRuleId = input.SpeciesRuleId,
            SiteId = input.SiteId, EvidenceId = input.EvidenceId, Tag = tag
        });
        AuditHelper.Append(db, tenant, user, "Taslak hayvan kaydı oluşturuldu", "Kampanya Yönetimi");
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException) { db.ChangeTracker.Clear(); throw; }
        return input.CommandId;
    }

    public async Task ApproveAsync(Guid animalId, AnimalApproval input, CancellationToken ct = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        try
        {
            var (id, actor) = await ScopeAsync(ct, allowReviewer: true);
            var mandate = await db.TenantAccessProfiles.AsNoTracking()
                .Where(x => x.TenantId == id && x.UserId == actor).Select(x => x.AnimalReviewMandateId).SingleOrDefaultAsync(ct);
            if (mandate == null) throw new UnauthorizedAccessException();
            var animal = await db.CampaignAnimals.SingleOrDefaultAsync(x => x.TenantId == id && x.Id == animalId, ct)
                ?? throw new KeyNotFoundException();
            await db.Entry(animal).ReloadAsync(ct);
            await EnsureOperationScopeAsync(id, animal.OperationId, ct);
            if (animal.ApprovedBy == actor && animal.ReviewEvidenceId == input.EvidenceId) return;
            if (animal.Unavailable || animal.Revision != input.Revision || animal.ApprovedBy != null || animal.CreatedBy == actor)
                throw new InvalidOperationException("Güncel taslak ve bağımsız inceleme gereklidir.");
            var capacity = await db.CampaignProducts.AsNoTracking()
                .Where(x => x.TenantId == id && x.Id == animal.ProductId && x.Enabled && x.OperationId == animal.OperationId
                    && x.Operation.Status == CampaignOperationStatus.Active && x.SpeciesRuleId == animal.SpeciesRuleId
                    && x.SpeciesRule!.Status == SpeciesRuleStatus.Approved && db.OperationSites.Any(s =>
                        s.TenantId == id && s.Id == animal.SiteId && s.Active && s.RegionId == x.Operation.RegionId))
                .Select(x => (int?)x.SpeciesRule!.CapacityUnitsPerRecord).SingleOrDefaultAsync(ct);
            if (capacity is null or < 1 or > 10000 || !await db.EvidenceDocuments.AnyAsync(x => x.TenantId == id && x.Id == input.EvidenceId, ct))
                throw new InvalidOperationException("Geçerli saha, kapasite kuralı ve uygunluk belgesi gereklidir.");

            animal.ApprovedBy = actor;
            animal.ApprovedAtUtc = DateTime.UtcNow;
            animal.ReviewerMandateId = mandate;
            animal.ReviewEvidenceId = input.EvidenceId;
            animal.CapacitySnapshot = capacity;
            animal.Revision = Guid.NewGuid();
            for (var number = 1; number <= capacity.Value; number++)
                db.Add(new CampaignAnimalSlot { TenantId = id, AnimalId = animal.Id, Number = number, Code = $"SL-{animal.Id:N}-{number}" });
            AuditHelper.Append(db, tenant, user, $"Hayvan sicili onaylandı ({animal.Id})", "Kampanya Yönetimi");
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch { db.ChangeTracker.Clear(); throw; }
    }

    public async Task<List<CampaignAnimalSlot>> SlotsAsync(Guid animalId, CancellationToken ct = default)
    {
        var (id, _) = await ScopeAsync(ct, allowReviewer: true);
        var operation = await db.CampaignAnimals.Where(x => x.TenantId == id && x.Id == animalId)
            .Select(x => (Guid?)x.OperationId).SingleOrDefaultAsync(ct) ?? throw new KeyNotFoundException();
        await EnsureOperationScopeAsync(id, operation, ct);
        return await db.Set<CampaignAnimalSlot>().AsNoTracking().Where(x => x.TenantId == id && x.AnimalId == animalId)
            .OrderBy(x => x.Number).ToListAsync(ct);
    }

    public async Task<List<AnimalGroupRow>> GroupsAsync(Guid operationId, CancellationToken ct = default)
    {
        var (id, _) = await ScopeAsync(ct, allowReviewer: true);
        await EnsureOperationScopeAsync(id, operationId, ct);
        return await db.Set<CampaignAnimalGroup>().AsNoTracking().Where(g => g.TenantId == id && g.OperationId == operationId)
            .OrderBy(g => g.Name).Select(g => new AnimalGroupRow(g, db.Set<CampaignGroupMember>()
                .Where(m => m.TenantId == id && m.GroupId == g.Id).OrderBy(m => m.AnimalId).Select(m => m.AnimalId).ToList())).ToListAsync(ct);
    }

    public async Task<GroupOverview> GroupOverviewAsync(Guid groupId, CancellationToken ct = default)
    {
        var (id, _) = await ScopeAsync(ct, allowReviewer: true);
        var group = await db.Set<CampaignAnimalGroup>().AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == id && x.Id == groupId, ct)
            ?? throw new KeyNotFoundException();
        await EnsureOperationScopeAsync(id, group.OperationId, ct);
        var animals = db.CampaignAnimals.Where(a => a.TenantId == id && db.Set<CampaignGroupMember>().Any(m =>
            m.TenantId == id && m.GroupId == group.Id && m.AnimalId == a.Id));
        var totals = await animals.GroupBy(a => a.OperationId).Select(g => new
        {
            Animals = g.Count(), Unavailable = g.Count(a => a.Unavailable), Slots = g.Sum(a => a.CapacitySnapshot ?? 0)
        }).SingleOrDefaultAsync(ct);
        return new(group.Id, group.Name, group.SiteId, group.ApprovedBy.HasValue, group.Cancelled,
            totals?.Animals ?? 0, totals?.Unavailable ?? 0, totals?.Slots ?? 0);
    }

    public async Task<List<RegistrySeasonRow>> SeasonOverviewAsync(Guid seasonId, CancellationToken ct = default)
    {
        var (id, actor) = await ScopeAsync(ct, allowReviewer: true);
        var region = await db.TenantAccessProfiles.Where(x => x.TenantId == id && x.UserId == actor)
            .Select(x => x.RegistryRegionId).SingleOrDefaultAsync(ct);
        return await db.CampaignOperations.AsNoTracking().Where(x => x.TenantId == id && x.SeasonId == seasonId
            && x.AidKind == CampaignAidKind.Qurbani && (region == null || x.RegionId == region)).OrderBy(x => x.Campaign.Title)
            .Select(x => new RegistrySeasonRow(x.Id, x.Campaign.Title,
                db.CampaignAnimals.Count(a => a.TenantId == id && a.OperationId == x.Id),
                db.CampaignAnimals.Count(a => a.TenantId == id && a.OperationId == x.Id && a.ApprovedBy != null && !a.Unavailable),
                db.Set<CampaignAnimalGroup>().Count(g => g.TenantId == id && g.OperationId == x.Id && g.ApprovedBy != null && !g.Cancelled)))
            .ToListAsync(ct);
    }

    public async Task<Guid> CreateGroupAsync(AnimalGroupInput input, CancellationToken ct = default)
    {
        var (id, actor) = await ScopeAsync(ct);
        await EnsureOperationScopeAsync(id, input.OperationId, ct);
        var name = input.Name?.Trim() ?? "";
        var animals = input.AnimalIds?.Distinct().Order().ToArray() ?? [];
        if (input.CommandId == Guid.Empty || name.Length is < 1 or > 120 || animals.Length == 0 || animals.Length != input.AnimalIds?.Length)
            throw new InvalidOperationException("Grup adı ve benzersiz hayvan kayıtları gereklidir.");
        var creationHash = Fingerprint(input with { Name = name, AnimalIds = animals });
        var previous = await db.Set<CampaignAnimalGroup>().AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == id && x.Id == input.CommandId, ct);
        if (previous != null)
        {
            if (previous.CreatedBy == actor && previous.CreationHash == creationHash) return previous.Id;
            var members = await db.Set<CampaignGroupMember>().Where(x => x.TenantId == id && x.GroupId == previous.Id).Select(x => x.AnimalId).ToArrayAsync(ct);
            if (previous.CreationHash == null && previous.CreatedBy == actor && previous.OperationId == input.OperationId && previous.SiteId == input.SiteId
                && previous.Name == name && members.Order().SequenceEqual(animals)) return previous.Id;
            throw new InvalidOperationException("İşlem referansı kullanılmış.");
        }
        await EnsureGroupEligibleAsync(id, input.OperationId, input.SiteId, animals, ct);
        db.Add(new CampaignAnimalGroup { Id = input.CommandId, TenantId = id, CreationHash = creationHash, OperationId = input.OperationId,
            SiteId = input.SiteId, Name = name, CreatedBy = actor, Code = $"GR-{input.CommandId:N}" });
        foreach (var animal in animals)
            db.Add(new CampaignGroupMember { TenantId = id, OperationId = input.OperationId, SiteId = input.SiteId,
                GroupId = input.CommandId, AnimalId = animal, Code = $"GM-{Guid.NewGuid():N}" });
        AuditHelper.Append(db, tenant, user, $"Grup taslağı oluşturuldu ({input.CommandId})", "Kampanya Yönetimi");
        try { await db.SaveChangesAsync(ct); }
        catch { db.ChangeTracker.Clear(); throw; }
        return input.CommandId;
    }

    private async Task EnsureGroupEligibleAsync(Guid id, Guid operationId, Guid siteId, Guid[] animals, CancellationToken ct)
    {
        if (!await db.CampaignOperations.AnyAsync(x => x.TenantId == id && x.Id == operationId
            && x.Status == CampaignOperationStatus.Active && db.OperationSites.Any(s => s.TenantId == id
            && s.Id == siteId && s.Active && s.RegionId == x.RegionId), ct)
            || await db.CampaignAnimals.CountAsync(x => x.TenantId == id && x.OperationId == operationId && x.SiteId == siteId
                && !x.Unavailable && x.ApprovedBy != null && animals.Contains(x.Id), ct) != animals.Length
            || await db.Set<CampaignGroupMember>().AnyAsync(x => x.TenantId == id && x.Active && animals.Contains(x.AnimalId), ct))
            throw new InvalidOperationException("Aynı sahada, onaylı ve aktif gruba atanmamış kayıtlar gereklidir.");
    }

    public async Task ApproveGroupAsync(Guid groupId, Guid revision, CancellationToken ct = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        try
        {
            var (id, actor) = await ScopeAsync(ct);
            var group = await db.Set<CampaignAnimalGroup>().SingleOrDefaultAsync(x => x.TenantId == id && x.Id == groupId, ct)
                ?? throw new KeyNotFoundException();
            await db.Entry(group).ReloadAsync(ct);
            await EnsureOperationScopeAsync(id, group.OperationId, ct);
            if (group.Cancelled) throw new InvalidOperationException("Grup iptal edilmiş.");
            if (group.ApprovedBy == actor) return;
            if (group.ApprovedBy != null || group.Revision != revision || group.CreatedBy == actor)
                throw new InvalidOperationException("Güncel grup taslağı ve bağımsız onay gereklidir.");
            var members = await db.Set<CampaignGroupMember>().Where(x => x.TenantId == id && x.GroupId == groupId).ToListAsync(ct);
            await EnsureGroupEligibleAsync(id, group.OperationId, group.SiteId, members.Select(x => x.AnimalId).ToArray(), ct);
            foreach (var member in members) member.Active = true;
            group.ApprovedBy = actor;
            group.ApprovedAtUtc = DateTime.UtcNow;
            group.Revision = Guid.NewGuid();
            AuditHelper.Append(db, tenant, user, $"Grup üyeliği onaylandı ({groupId})", "Kampanya Yönetimi");
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch { db.ChangeTracker.Clear(); throw; }
    }
}
