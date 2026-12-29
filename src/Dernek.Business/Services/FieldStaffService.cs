using System.Data;
using System.Security.Cryptography;
using System.Text;
using Dernek.Common.Enums;
using Dernek.Data.Persistence;
using Dernek.Data.Tenancy;
using Dernek.Domain.Entities;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

namespace Dernek.Business.Services;

public sealed record FieldTeamInput(Guid CommandId, Guid OperationId, Guid SiteId, Guid OrganizationTeamId, int Capacity);
public sealed record FieldInviteInput(Guid CommandId, Guid FieldTeamId, Guid StaffId, long TelegramId, Guid EvidenceId, bool Lead);
public sealed record FieldInvite(string Value, DateTime ExpiresAtUtc);
public sealed record FieldTeamRow(Guid Id, Guid TeamId, string Name, Guid SiteId, int Capacity);
public sealed record StaffGrantRow(Guid Id, Guid TeamId, string StaffName, bool Lead, DateTime ExpiresAtUtc, bool Verified, bool Revoked, Guid Revision);
public sealed record FieldOption(Guid Id, string Name);
public sealed record FieldStaffOptions(List<FieldOption> Teams, List<FieldOption> Sites);
public sealed record FieldClaim(string Code);

public sealed class FieldStaffService(DernekDbContext db, CampaignAnimalService registry, ITenantContext tenant,
    ICurrentUserContext user, IDataProtectionProvider protection)
{
    private readonly IDataProtector protector = protection.CreateProtector("Dernek.FieldInvite.v1");
    private static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

    private async Task<(Guid Id, Guid Actor)> ScopeAsync(Guid operation, CancellationToken ct)
    {
        var scope = await registry.ScopeAsync(ct);
        await registry.EnsureOperationScopeAsync(scope.TenantId, operation, ct);
        return scope;
    }

    public async Task<FieldStaffOptions> OptionsAsync(Guid operation, CancellationToken ct = default)
    {
        var (id, _) = await ScopeAsync(operation, ct);
        var teams = await db.OrganizationTeams.AsNoTracking().Where(x => x.TenantId == id).OrderBy(x => x.Name)
            .Select(x => new FieldOption(x.Id, x.Name)).ToListAsync(ct);
        var sites = await db.OperationSites.AsNoTracking().Where(x => x.TenantId == id && x.Active &&
            db.CampaignOperations.Any(o => o.TenantId == id && o.Id == operation && o.RegionId == x.RegionId))
            .OrderBy(x => x.Name).Select(x => new FieldOption(x.Id, x.Name)).ToListAsync(ct);
        return new(teams, sites);
    }

    public async Task<List<FieldTeamRow>> TeamsAsync(Guid operation, CancellationToken ct = default)
    {
        var (id, _) = await ScopeAsync(operation, ct);
        return await (from t in db.Set<OperationFieldTeam>() join erp in db.OrganizationTeams on new { t.TenantId, Id = t.OrganizationTeamId }
            equals new { erp.TenantId, erp.Id } where t.TenantId == id && t.OperationId == operation orderby erp.Name
            select new FieldTeamRow(t.Id, erp.Id, erp.Name, t.SiteId, t.Capacity)).ToListAsync(ct);
    }

    public async Task<Guid> CreateTeamAsync(FieldTeamInput input, CancellationToken ct = default)
    {
        var (id, actor) = await ScopeAsync(input.OperationId, ct);
        var prior = await db.Set<OperationFieldTeam>().AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == id && x.Id == input.CommandId, ct);
        if (prior != null)
        {
            if (prior.CreatedBy == actor && prior.OperationId == input.OperationId && prior.SiteId == input.SiteId &&
                prior.OrganizationTeamId == input.OrganizationTeamId && prior.Capacity == input.Capacity) return prior.Id;
            throw new InvalidOperationException("İşlem referansı kullanılmış.");
        }
        if (input.CommandId == Guid.Empty || input.Capacity < 1 ||
            !await db.OrganizationTeams.AnyAsync(x => x.TenantId == id && x.Id == input.OrganizationTeamId, ct)
            || !await db.CampaignOperations.AnyAsync(x => x.TenantId == id && x.Id == input.OperationId && x.Status == CampaignOperationStatus.Active
                && db.OperationSites.Any(s => s.TenantId == id && s.Id == input.SiteId && s.Active && s.RegionId == x.RegionId), ct))
            throw new InvalidOperationException("Etkin kampanya, saha ve dernek ekibi gereklidir.");
        db.Add(new OperationFieldTeam { Id = input.CommandId, Code = $"FT-{input.CommandId:N}", CreatedBy = actor,
            TenantId = id, OrganizationTeamId = input.OrganizationTeamId, OperationId = input.OperationId, SiteId = input.SiteId, Capacity = input.Capacity });
        await SaveAsync(input.CommandId, "Saha ekibi tanımlandı", ct);
        return input.CommandId;
    }

    internal async Task<OperationFieldTeam> TeamAsync(Guid teamId, CancellationToken ct)
    {
        var (id, _) = await registry.ScopeAsync(ct);
        var team = await db.Set<OperationFieldTeam>().AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == id && x.Id == teamId, ct)
            ?? throw new KeyNotFoundException();
        await registry.EnsureOperationScopeAsync(id, team.OperationId, ct);
        return team;
    }

    public async Task<List<FieldOption>> StaffAsync(Guid teamId, CancellationToken ct = default)
    {
        var team = await TeamAsync(teamId, ct);
        return await db.HrStaff.Where(x => x.TenantId == team.TenantId && x.TeamId == team.OrganizationTeamId && x.Status == HrStatus.Active)
            .OrderBy(x => x.FullName).Select(x => new FieldOption(x.Id, x.FullName)).ToListAsync(ct);
    }

    public async Task<List<StaffGrantRow>> GrantsAsync(Guid teamId, CancellationToken ct = default)
    {
        var team = await TeamAsync(teamId, ct);
        return await (from g in db.Set<FieldStaffGrant>() join h in db.HrStaff on new { g.TenantId, Id = g.StaffId } equals new { h.TenantId, h.Id }
            where g.TenantId == team.TenantId && g.FieldTeamId == teamId orderby h.FullName
            select new StaffGrantRow(g.Id, teamId, h.FullName, g.Lead, g.ExpiresAtUtc, g.VerifiedAtUtc != null, g.RevokedAtUtc != null, g.Revision)).ToListAsync(ct);
    }

    public async Task<FieldInvite> InviteAsync(FieldInviteInput input, CancellationToken ct = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            var team = await TeamAsync(input.FieldTeamId, ct);
            var id = team.TenantId;
            var actor = user.UserId!.Value;
            var now = DateTime.UtcNow;
            var grants = db.Set<FieldStaffGrant>();
            var previous = await grants.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == id && x.Id == input.CommandId, ct);
            if (previous != null)
            {
                if (previous.IssuedBy == actor && previous.StaffId == input.StaffId && previous.FieldTeamId == team.Id && previous.EvidenceId == input.EvidenceId
                    && previous.ExpectedTelegramId == input.TelegramId && previous.Lead == input.Lead && previous.ProtectedInvite != null
                    && previous.RevokedAtUtc == null && previous.ExpiresAtUtc > now)
                    return new(protector.Unprotect(previous.ProtectedInvite), previous.ExpiresAtUtc);
                throw new InvalidOperationException("Davet artık kullanılamıyor.");
            }
            if (input.CommandId == Guid.Empty || input.TelegramId <= 0 || !await db.EvidenceDocuments.AnyAsync(x => x.TenantId == id && x.Id == input.EvidenceId, ct)
                || !await db.HrStaff.AnyAsync(x => x.TenantId == id && x.Id == input.StaffId && x.TeamId == team.OrganizationTeamId && x.Status == HrStatus.Active, ct)
                || await grants.AnyAsync(x => x.TenantId == id && x.RevokedAtUtc == null &&
                    ((x.ExpectedTelegramId == input.TelegramId && x.StaffId != input.StaffId) || (x.StaffId == input.StaffId && x.ExpectedTelegramId != input.TelegramId)), ct))
                throw new InvalidOperationException("Aktif ekip üyesi ve belgeli kimlik eşleşmesi gereklidir.");
            var value = Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
            var row = new FieldStaffGrant { Id = input.CommandId, Code = $"FG-{input.CommandId:N}", TenantId = id, OperationId = team.OperationId,
                SiteId = team.SiteId, StaffId = input.StaffId, FieldTeamId = team.Id, ExpectedTelegramId = input.TelegramId, EvidenceId = input.EvidenceId,
                IssuedBy = actor, Lead = input.Lead, InviteHash = Hash(value), ProtectedInvite = protector.Protect(value), ExpiresAtUtc = now.AddHours(24) };
            grants.Add(row);
            await SaveAsync(row.Id, "Saha daveti hazırlandı", ct);
            await tx.CommitAsync(ct);
            return new(value, row.ExpiresAtUtc);
        }
        catch { db.ChangeTracker.Clear(); throw; }
    }

    internal IQueryable<FieldStaffGrant> ActiveMemberships(Guid tenantId, long telegramId) =>
        Memberships(tenantId, telegramId, allowUpcoming: false);

    // Davet görev başlamadan doğrulanabilir. Görev, medya ve bildirimler dönem açılana kadar kapalı kalır.
    private IQueryable<FieldStaffGrant> Memberships(Guid tenantId, long telegramId, bool allowUpcoming) =>
        db.Set<FieldStaffGrant>().Where(g => g.TenantId == tenantId && g.ExpectedTelegramId == telegramId && g.RevokedAtUtc == null
            && db.Tenants.Any(t => t.Id == tenantId && t.Status == TenantStatus.Active)
            && db.Set<OperationFieldTeam>().Any(t => t.TenantId == tenantId && t.Id == g.FieldTeamId &&
                t.SiteId == g.SiteId && t.OperationId == g.OperationId &&
                db.HrStaff.Any(h => h.TenantId == tenantId && h.Id == g.StaffId && h.TeamId == t.OrganizationTeamId && h.Status == HrStatus.Active))
            && db.OperationSites.Any(s => s.TenantId == tenantId && s.Id == g.SiteId && s.Active)
            && db.CampaignOperations.Any(o => o.TenantId == tenantId && o.Id == g.OperationId && o.Status == CampaignOperationStatus.Active &&
                (allowUpcoming || o.StartUtc <= DateTime.UtcNow) && o.EndUtc > DateTime.UtcNow &&
                (o.SeasonId == null || o.Season!.Status == CampaignSeasonStatus.Active &&
                    (allowUpcoming || o.Season.StartUtc <= DateTime.UtcNow) && o.Season.EndUtc > DateTime.UtcNow)));

    public async Task ClaimAsync(Guid tenantId, long signedTelegramId, FieldClaim input, CancellationToken ct = default, string locale = "tr")
    {
        if (input.Code?.Length != 48) throw new UnauthorizedAccessException();
        var hash = Hash(input.Code);
        var row = await Memberships(tenantId, signedTelegramId, allowUpcoming: true).SingleOrDefaultAsync(x => x.InviteHash == hash, ct) ?? throw new UnauthorizedAccessException();
        if (row.VerifiedAtUtc.HasValue || row.ExpiresAtUtc <= DateTime.UtcNow) throw new UnauthorizedAccessException();
        row.Locale = locale == "en" ? "en" : "tr";
        row.VerifiedAtUtc = DateTime.UtcNow; row.ProtectedInvite = null; row.Revision = Guid.NewGuid();
        db.AuditLogs.Add(new AuditLogEntry { TenantId = tenantId, Code = $"AUD-{Guid.NewGuid():N}", Actor = row.StaffId.ToString(),
            ModuleLabel = "Saha Ekibi", Action = $"Saha kimliği doğrulandı ({row.Id})" });
        try { await db.SaveChangesAsync(ct); } catch { db.ChangeTracker.Clear(); throw; }
    }

    public async Task RevokeAsync(Guid key, LabelRevoke input, CancellationToken ct = default)
    {
        var (id, actor) = await registry.ScopeAsync(ct);
        var row = await db.Set<FieldStaffGrant>().SingleOrDefaultAsync(x => x.TenantId == id && x.Id == key, ct) ?? throw new KeyNotFoundException();
        await registry.EnsureOperationScopeAsync(id, row.OperationId, ct);
        await db.Entry(row).ReloadAsync(ct);
        var reason = input.Reason?.Trim() ?? "";
        if (row.RevokedBy == actor && row.RevocationReason == reason) return;
        if (row.RevokedAtUtc != null || row.Revision != input.Revision || reason.Length is < 1 or > 500)
            throw new InvalidOperationException("Güncel yetki ve gerekçe gereklidir.");
        row.RevokedBy = actor; row.RevocationReason = reason; row.RevokedAtUtc = DateTime.UtcNow; row.ProtectedInvite = null; row.Revision = Guid.NewGuid();
        await SaveAsync(row.Id, "Saha erişimi iptal edildi", ct);
    }

    private async Task SaveAsync(Guid key, string action, CancellationToken ct)
    {
        AuditHelper.Append(db, tenant, user, $"{action} ({key})", "Saha Ekibi");
        try { await db.SaveChangesAsync(ct); } catch { db.ChangeTracker.Clear(); throw; }
    }
}
