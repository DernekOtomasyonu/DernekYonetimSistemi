using System.Security.Cryptography;
using System.Text;
using Dernek.Data.Persistence;
using Dernek.Data.Tenancy;
using Dernek.Domain.Entities;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

namespace Dernek.Business.Services;

public sealed record LabelInput(Guid CommandId, Guid OperationId, Guid? AnimalId, Guid? GroupId, Guid Revision, Guid? WaterProjectId = null, Guid? ShareId = null);
public sealed record LabelResult(Guid Id, Guid Revision, string Value);
public sealed record LabelTarget(Guid OperationId, Guid? AnimalId, Guid? GroupId, string Name, Guid? WaterProjectId = null, Guid? ShareId = null);
public sealed record LabelReference(Guid Id, Guid Revision, Guid? AnimalId, Guid? GroupId, Guid? WaterProjectId = null, Guid? ShareId = null);
public sealed record LabelRevoke(Guid Revision, string Reason);
public sealed record LabelScan(string Value);

public sealed class OperationLabelService(DernekDbContext db, CampaignAnimalService registry, ITenantContext tenant,
    ICurrentUserContext user, IDataProtectionProvider protection)
{
    private readonly IDataProtector protector = protection.CreateProtector("Dernek.OperationLabel.v1");
    private static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.ASCII.GetBytes(value)));

    public async Task<List<LabelReference>> ListAsync(Guid operation, CancellationToken ct = default)
    {
        var (id, _) = await registry.ScopeAsync(ct);
        await registry.EnsureOperationScopeAsync(id, operation, ct);
        return await db.Set<OperationTrackingLabel>().AsNoTracking().Where(x => x.TenantId == id && x.OperationId == operation
            && x.RevokedAtUtc == null).Select(x => new LabelReference(x.Id, x.Revision, x.AnimalId, x.GroupId, x.WaterProjectId, x.ShareId)).ToListAsync(ct);
    }

    private async Task<LabelTarget> TargetAsync(OperationTrackingLabel label, Guid? revision, CancellationToken ct)
    {
        await registry.EnsureOperationScopeAsync(label.TenantId, label.OperationId, ct);
        if (label.WaterProjectId.HasValue)
        {
            var title = await (from w in db.Set<WaterProject>() join p in db.ProjectEvents on new { w.TenantId, Id = w.ProjectEventId } equals new { p.TenantId, p.Id }
                where w.TenantId == label.TenantId && w.Id == label.WaterProjectId && w.OperationId == label.OperationId && (revision == null || revision == w.Revision)
                select p.Title).SingleOrDefaultAsync(ct);
            return new(label.OperationId, null, null, title ?? throw new KeyNotFoundException(), label.WaterProjectId);
        }
        if (label.ShareId.HasValue)
        {
            var code = await db.CampaignShares.Where(s => s.TenantId == label.TenantId && s.Id == label.ShareId && s.Order.OperationId == label.OperationId
                && s.Status != CampaignShareStatus.Cancelled && (revision == null || revision == s.Revision)).Select(s => s.Code).SingleOrDefaultAsync(ct);
            return new(label.OperationId, null, null, code ?? throw new KeyNotFoundException(), null, label.ShareId);
        }
        var name = label.AnimalId.HasValue
            ? await db.CampaignAnimals.Where(x => x.TenantId == label.TenantId && x.OperationId == label.OperationId && x.Id == label.AnimalId
                && !x.Unavailable && x.ApprovedBy != null && (revision == null || x.Revision == revision)).Select(x => x.Tag).SingleOrDefaultAsync(ct)
            : await db.Set<CampaignAnimalGroup>().Where(x => x.TenantId == label.TenantId && x.OperationId == label.OperationId && x.Id == label.GroupId
                && !x.Cancelled && x.ApprovedBy != null && (revision == null || x.Revision == revision)).Select(x => x.Name).SingleOrDefaultAsync(ct);
        return new(label.OperationId, label.AnimalId, label.GroupId, name ?? throw new KeyNotFoundException());
    }

    public async Task<Guid> IssueAsync(LabelInput input, CancellationToken ct = default)
    {
        var (id, actor) = await registry.ScopeAsync(ct);
        await registry.EnsureOperationScopeAsync(id, input.OperationId, ct);
        if (input.CommandId == Guid.Empty || new[] { input.AnimalId, input.GroupId, input.WaterProjectId, input.ShareId }.Count(x => x.HasValue) != 1) throw new InvalidOperationException("Etiket hedefi geçersiz.");
        var prior = await db.Set<OperationTrackingLabel>().AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == id && x.Id == input.CommandId, ct);
        if (prior != null)
        {
            if (prior.CreatedBy == actor && prior.OperationId == input.OperationId && prior.TargetRevision == input.Revision
                && prior.AnimalId == input.AnimalId && prior.GroupId == input.GroupId && prior.ShareId == input.ShareId && prior.WaterProjectId == input.WaterProjectId) return prior.Id;
            throw new InvalidOperationException("İşlem referansı kullanılmış.");
        }
        var value = string.Create(30, 0, static (chars, _) =>
        {
            for (var i = 0; i < chars.Length; i++) chars[i] = (char)('0' + RandomNumberGenerator.GetInt32(10));
        });
        var label = new OperationTrackingLabel { Id = input.CommandId, TenantId = id, Code = $"LBL-{input.CommandId:N}",
            CreatedBy = actor, OperationId = input.OperationId, AnimalId = input.AnimalId, GroupId = input.GroupId,
            WaterProjectId = input.WaterProjectId, ShareId = input.ShareId, TargetRevision = input.Revision, TokenHash = Hash(value), ProtectedValue = protector.CreateProtector(id.ToString()).Protect(value) };
        await TargetAsync(label, input.Revision, ct);
        db.Add(label);
        await SaveAsync(label.Id, "Etiket oluşturuldu", ct);
        return label.Id;
    }

    private async Task<OperationTrackingLabel> FindAsync(Guid id, Guid key, CancellationToken ct)
    {
        var row = await db.Set<OperationTrackingLabel>().SingleOrDefaultAsync(x => x.TenantId == id && x.Id == key, ct) ?? throw new KeyNotFoundException();
        await db.Entry(row).ReloadAsync(ct);
        await registry.EnsureOperationScopeAsync(id, row.OperationId, ct);
        return row;
    }

    public async Task<LabelResult> PrintAsync(Guid key, CancellationToken ct = default)
    {
        var (id, _) = await registry.ScopeAsync(ct);
        var label = await FindAsync(id, key, ct);
        if (label.RevokedAtUtc.HasValue) throw new KeyNotFoundException();
        await TargetAsync(label, null, ct);
        return new(label.Id, label.Revision, protector.CreateProtector(id.ToString()).Unprotect(label.ProtectedValue));
    }

    public async Task<LabelTarget> ResolveAsync(LabelScan input, CancellationToken ct = default)
    {
        var (id, _) = await registry.ScopeAsync(ct);
        if (input.Value?.Length != 30 || !input.Value.All(char.IsAsciiDigit)) throw new KeyNotFoundException();
        var hash = Hash(input.Value);
        var label = await db.Set<OperationTrackingLabel>().AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == id &&
            x.TokenHash == hash && x.RevokedAtUtc == null, ct) ?? throw new KeyNotFoundException();
        return await TargetAsync(label, null, ct);
    }

    public async Task RevokeAsync(Guid key, LabelRevoke input, CancellationToken ct = default)
    {
        var (id, actor) = await registry.ScopeAsync(ct);
        var row = await FindAsync(id, key, ct);
        var reason = input.Reason?.Trim() ?? "";
        if (row.RevokedBy == actor && row.RevocationReason == reason) return;
        if (row.RevokedAtUtc.HasValue || input.Revision != row.Revision || reason.Length is < 1 or > 500)
            throw new InvalidOperationException("Güncel etiket ve gerekçe gereklidir.");
        row.RevokedAtUtc = DateTime.UtcNow; row.RevokedBy = actor; row.RevocationReason = reason; row.Revision = Guid.NewGuid();
        await SaveAsync(key, "Etiket iptal edildi", ct);
    }

    private async Task SaveAsync(Guid key, string action, CancellationToken ct)
    {
        AuditHelper.Append(db, tenant, user, $"{action} ({key})", "Kampanya Yönetimi");
        try { await db.SaveChangesAsync(ct); }
        catch { db.ChangeTracker.Clear(); throw; }
    }
}
