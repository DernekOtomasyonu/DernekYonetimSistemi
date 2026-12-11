using System.Data;
using System.Security.Cryptography;
using System.Text.Json;
using Dernek.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Dernek.Business.Services;

public sealed record RegistryDecision(Guid CommandId, Guid Revision, Guid EvidenceId, string Reason);
public sealed record AnimalDraftEdit(RegistryDecision Change, string Tag, Guid SiteId);
public sealed record GroupDraftEdit(RegistryDecision Change, string Name, Guid[] AnimalIds);

public sealed partial class CampaignAnimalService
{
    public Task EditAnimalAsync(Guid animalId, AnimalDraftEdit input, CancellationToken ct = default) =>
        ChangeAsync(animalId, "AnimalDraftEdited", input.Change, input, async id =>
        {
            var animal = await LoadAnimalAsync(id, animalId, input.Change.Revision, ct);
            var tag = input.Tag?.Trim().ToUpperInvariant() ?? "";
            if (animal.ApprovedBy != null || animal.Unavailable || tag.Length is < 1 or > 120)
                throw new InvalidOperationException("Geçerli etiket ve açık taslak gereklidir.");
            if (!await db.CampaignOperations.AnyAsync(x => x.TenantId == id && x.Id == animal.OperationId &&
                x.Status == CampaignOperationStatus.Active && db.OperationSites.Any(s => s.TenantId == id &&
                    s.Id == input.SiteId && s.Active && s.RegionId == x.RegionId), ct))
                throw new InvalidOperationException("Kampanya ve saha etkin olmalıdır.");
            animal.Tag = tag;
            animal.SiteId = input.SiteId;
            animal.EvidenceId = input.Change.EvidenceId;
            return animal.Revision = Guid.NewGuid();
        }, ct);

    public Task WithdrawAnimalAsync(Guid animalId, RegistryDecision input, CancellationToken ct = default) =>
        ChangeAsync(animalId, "AnimalUnavailable", input, input, async id =>
        {
            var animal = await LoadAnimalAsync(id, animalId, input.Revision, ct);
            if (animal.Unavailable) throw new InvalidOperationException("Kayıt zaten kullanım dışı.");
            animal.Unavailable = true;
            return animal.Revision = Guid.NewGuid();
        }, ct);

    public Task EditGroupAsync(Guid groupId, GroupDraftEdit input, CancellationToken ct = default) =>
        ChangeAsync(groupId, "GroupDraftEdited", input.Change, input, async id =>
        {
            var group = await LoadGroupAsync(id, groupId, input.Change.Revision, ct);
            var name = input.Name?.Trim() ?? "";
            var animals = input.AnimalIds?.Distinct().ToArray() ?? [];
            if (group.ApprovedBy.HasValue || name.Length is < 1 or > 120 || animals.Length == 0 || animals.Length != input.AnimalIds?.Length)
                throw new InvalidOperationException("Geçerli grup taslağı ve üyeler gereklidir.");
            await EnsureGroupEligibleAsync(id, group.OperationId, group.SiteId, animals, ct);
            var members = await db.Set<CampaignGroupMember>().Where(x => x.TenantId == id && x.GroupId == groupId).ToListAsync(ct);
            var desired = animals.ToHashSet();
            foreach (var member in members)
                if (!desired.Remove(member.AnimalId)) db.Remove(member);
            foreach (var animal in desired)
                db.Add(new CampaignGroupMember { TenantId = id, OperationId = group.OperationId, SiteId = group.SiteId,
                    GroupId = groupId, AnimalId = animal, Code = $"GM-{Guid.NewGuid():N}" });
            group.Name = name;
            return group.Revision = Guid.NewGuid();
        }, ct);

    public Task CancelGroupAsync(Guid groupId, RegistryDecision input, CancellationToken ct = default) =>
        ChangeAsync(groupId, "GroupCancelled", input, input, async id =>
        {
            var group = await LoadGroupAsync(id, groupId, input.Revision, ct);
            // Kesinleşmiş üyelikler ancak görev ve atama bağımlılıkları kontrol edilen yeniden planlamayla bırakılır.
            if (group.ApprovedBy.HasValue) throw new InvalidOperationException("Onaylanmış grup için yeniden planlama gerekir.");
            group.Cancelled = true;
            return group.Revision = Guid.NewGuid();
        }, ct);

    public async Task<List<CampaignRegistryChange>> HistoryAsync(Guid operationId, CancellationToken ct = default)
    {
        var (id, _) = await ScopeAsync(ct, allowReviewer: true);
        await EnsureOperationScopeAsync(id, operationId, ct);
        return await db.Set<CampaignRegistryChange>().AsNoTracking().Where(x => x.TenantId == id &&
            (db.CampaignAnimals.Any(a => a.TenantId == id && a.OperationId == operationId && a.Id == x.AggregateId)
            || db.Set<CampaignAnimalGroup>().Any(g => g.TenantId == id && g.OperationId == operationId && g.Id == x.AggregateId)))
            .OrderByDescending(x => x.CreatedAtUtc).ThenByDescending(x => x.Id).ToListAsync(ct);
    }

    private async Task<CampaignAnimal> LoadAnimalAsync(Guid id, Guid key, Guid revision, CancellationToken ct)
    {
        var animal = await db.CampaignAnimals.SingleOrDefaultAsync(x => x.TenantId == id && x.Id == key, ct) ?? throw new KeyNotFoundException();
        await db.Entry(animal).ReloadAsync(ct);
        await EnsureOperationScopeAsync(id, animal.OperationId, ct);
        if (animal.Revision != revision) throw new InvalidOperationException("Sicil kaydı değişmiş.");
        return animal;
    }

    private async Task<CampaignAnimalGroup> LoadGroupAsync(Guid id, Guid key, Guid revision, CancellationToken ct)
    {
        var group = await db.Set<CampaignAnimalGroup>().SingleOrDefaultAsync(x => x.TenantId == id && x.Id == key, ct) ?? throw new KeyNotFoundException();
        await db.Entry(group).ReloadAsync(ct);
        await EnsureOperationScopeAsync(id, group.OperationId, ct);
        if (group.Revision != revision || group.Cancelled) throw new InvalidOperationException("Grup değişmiş veya iptal edilmiş.");
        return group;
    }

    private static string Fingerprint<T>(T value) => Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(value)));

    private async Task ChangeAsync<T>(Guid key, string action, RegistryDecision input, T request,
        Func<Guid, Task<Guid>> apply, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            var (id, actor) = await ScopeAsync(ct);
            var operation = action.StartsWith("Animal", StringComparison.Ordinal)
                ? await db.CampaignAnimals.Where(x => x.TenantId == id && x.Id == key).Select(x => (Guid?)x.OperationId).SingleOrDefaultAsync(ct)
                : await db.Set<CampaignAnimalGroup>().Where(x => x.TenantId == id && x.Id == key).Select(x => (Guid?)x.OperationId).SingleOrDefaultAsync(ct);
            await EnsureOperationScopeAsync(id, operation ?? throw new KeyNotFoundException(), ct);
            var reason = input.Reason?.Trim() ?? "";
            if (input.CommandId == Guid.Empty || reason.Length is < 1 or > 500)
                throw new InvalidOperationException("İşlem referansı ve gerekçe gereklidir.");
            var hash = Fingerprint(request);
            var prior = await db.Set<CampaignRegistryChange>().AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == id && x.Id == input.CommandId, ct);
            if (prior != null)
            {
                if (prior.ActorId == actor && prior.Action == action && prior.AggregateId == key && prior.RequestHash == hash) return;
                throw new InvalidOperationException("İşlem referansı kullanılmış.");
            }
            if (!await db.EvidenceDocuments.AnyAsync(x => x.TenantId == id && x.Id == input.EvidenceId, ct)) throw new KeyNotFoundException();
            var revision = await apply(id);
            db.Add(new CampaignRegistryChange { Id = input.CommandId, Code = $"RC-{input.CommandId:N}", TenantId = id, ActorId = actor,
                AggregateId = key, Action = action, Reason = reason, RequestHash = hash, EvidenceId = input.EvidenceId,
                PreviousRevision = input.Revision, ResultRevision = revision });
            AuditHelper.Append(db, tenant, user, $"{action} ({key})", "Kampanya Yönetimi");
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch { db.ChangeTracker.Clear(); throw; }
    }
}
