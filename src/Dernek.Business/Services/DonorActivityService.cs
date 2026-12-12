using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Dernek.Common.Constants;
using Dernek.Common.Enums;
using Dernek.Data.Persistence;
using Dernek.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Dernek.Business.Services;

public sealed record DonorOrderView(string Campaign, string Code, decimal Total, CurrencyCode Currency, CampaignOrderStatus Status);
public sealed record DonorShareView(string Order, int Unit, CampaignShareStatus Status, List<Guid> Media, string? AnimalTag = null, int? AnimalSlot = null);
public sealed record DonorWaterView(string OrderCode, string Project, WaterProjectStatus Status, List<string> ApprovedStages, List<Guid> Media);
public sealed record DonorActivity(List<DonorOrderView> Orders, List<DonorShareView> Shares, List<DonorWaterView> Water);
public sealed class DonorActivityService(DernekDbContext db)
{
    internal static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.ASCII.GetBytes(value)));

    public async Task<string> RedeemAsync(string slug, string value, CancellationToken ct)
    {
        if (value.Length != 48) throw new UnauthorizedAccessException();
        var hash = Hash(value);
        var now = DateTime.UtcNow;
        var row = await db.DonorAccessRequests.SingleOrDefaultAsync(x => x.InvitationHash == hash && x.InvitationExpiresUtc > now &&
            x.RedeemedAtUtc == null && x.Donor.Revision == x.ContactRevision && x.Status == DonorAccessRequestStatus.Prepared &&
            db.Tenants.Any(t => t.Id == x.TenantId && t.Slug == slug && t.Status == TenantStatus.Active), ct) ?? throw new UnauthorizedAccessException();
        var session = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        row.RedeemedAtUtc = now; row.InvitationHash = null; row.SessionHash = Hash(session);
        row.SessionExpiresUtc = now.AddHours(2); row.Revision = Guid.NewGuid();
        db.AuditLogs.Add(new AuditLogEntry { TenantId = row.TenantId, Code = $"AUD-{Guid.NewGuid():N}", Actor = row.DonorId.ToString(),
            ModuleLabel = "Bağışlar", Action = $"Belgeli erişim kullanıldı ({row.Id})" });
        try { await db.SaveChangesAsync(ct); } catch (DbUpdateConcurrencyException) { throw new UnauthorizedAccessException(); }
        return session;
    }

    private async Task<(Guid Tenant, Guid Donor)> OwnerAsync(ClaimsPrincipal principal, string? session, CancellationToken ct)
    {
        if (principal.Identity?.IsAuthenticated == true && principal.IsInRole(AppRoles.Member) &&
            Guid.TryParse(principal.FindFirstValue(AppClaims.TenantId), out var id) &&
            Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var actor))
        {
            var member = await db.Users.AsNoTracking().Where(x => x.TenantId == id && x.Id == actor && x.IsActive && x.Role == UserRole.Member &&
                db.Tenants.Any(t => t.Id == id && t.Status == TenantStatus.Active)).Select(x => x.MemberId).SingleOrDefaultAsync(ct) ?? throw new UnauthorizedAccessException();
            var donor = await db.Donors.Where(x => x.TenantId == id && x.MemberId == member).Select(x => (Guid?)x.Id).SingleOrDefaultAsync(ct);
            return (id, donor ?? Guid.Empty);
        }
        if (session?.Length != 64) throw new UnauthorizedAccessException();
        var tokenHash = Hash(session);
        var access = await db.DonorAccessRequests.AsNoTracking().Where(x => x.SessionHash == tokenHash && x.SessionExpiresUtc > DateTime.UtcNow
            && x.RedeemedAtUtc != null && x.Status == DonorAccessRequestStatus.Prepared && x.Donor.Revision == x.ContactRevision &&
            db.Tenants.Any(t => t.Id == x.TenantId && t.Status == TenantStatus.Active)).Select(x => new { x.TenantId, x.DonorId }).SingleOrDefaultAsync(ct)
            ?? throw new UnauthorizedAccessException();
        return (access.TenantId, access.DonorId);
    }

    private IQueryable<FieldMediaShare> Published(Guid id, Guid donor) =>
        db.Set<FieldMediaShare>().AsNoTracking().Where(link => link.TenantId == id &&
            db.CampaignShares.Any(s => s.TenantId == id && s.Id == link.ShareId && s.Order.DonorId == donor && s.Order.Status == CampaignOrderStatus.Settled) &&
            db.Set<FieldMedia>().Any(m => m.TenantId == id && m.Id == link.MediaId && m.State == FieldMediaState.Published));

    public async Task<DonorActivity> ReadAsync(ClaimsPrincipal principal, string? session, CancellationToken ct = default)
    {
        var (id, donor) = await OwnerAsync(principal, session, ct);
        var orders = await db.CampaignOrders.AsNoTracking().Where(x => x.TenantId == id && x.DonorId == donor).OrderByDescending(x => x.CreatedAtUtc)
            .Select(x => new DonorOrderView(x.Operation.Campaign.Title, x.Code, x.TotalAmount, x.Currency, x.Status)).ToListAsync(ct);
        var published = Published(id, donor);
        var placements = from item in db.Set<CampaignAllocationItem>()
            join slot in db.Set<CampaignAnimalSlot>() on new { item.TenantId, Id = item.SlotId } equals new { slot.TenantId, Id = (Guid?)slot.Id }
            join animal in db.CampaignAnimals on new { slot.TenantId, Id = slot.AnimalId } equals new { animal.TenantId, animal.Id }
            where item.TenantId == id && item.Committed
            select new { item.ShareId, animal.Tag, slot.Number };
        var shares = await db.CampaignShares.AsNoTracking().Where(x => x.TenantId == id && x.Order.DonorId == donor).OrderBy(x => x.Order.Code).ThenBy(x => x.UnitNumber)
            .Select(x => new DonorShareView(x.Order.Code, x.UnitNumber, x.Status, published.Where(m => m.ShareId == x.Id).Select(m => m.MediaId).ToList(),
                placements.Where(p => p.ShareId == x.Id).Select(p => p.Tag).SingleOrDefault(),
                placements.Where(p => p.ShareId == x.Id).Select(p => (int?)p.Number).SingleOrDefault())).ToListAsync(ct);
        var water = await (from order in db.CampaignOrders
            join project in db.Set<WaterProject>() on new { order.TenantId, Id = order.WaterProjectId } equals new { project.TenantId, Id = (Guid?)project.Id }
            join erp in db.ProjectEvents on new { project.TenantId, Id = project.ProjectEventId } equals new { erp.TenantId, erp.Id }
            where order.TenantId == id && order.DonorId == donor && order.Status == CampaignOrderStatus.Settled
            select new DonorWaterView(order.Code, erp.Title, project.Status,
                db.Set<WaterStage>().Where(x => x.TenantId == id && x.WaterProjectId == project.Id && x.ApprovedAtUtc != null)
                    .OrderBy(x => x.DueUtc).Select(x => x.Title).ToList(),
                db.Set<FieldMediaWaterOrder>().Where(x => x.TenantId == id && x.OrderId == order.Id &&
                    db.Set<FieldMedia>().Any(m => m.TenantId == id && m.Id == x.MediaId && m.State == FieldMediaState.Published))
                    .Select(x => x.MediaId).ToList())).ToListAsync(ct);
        return new(orders, shares, water);
    }

    public async Task<MediaFileResult> ReadMediaAsync(ClaimsPrincipal principal, string? session, Guid key, CancellationToken ct)
    {
        var (id, donor) = await OwnerAsync(principal, session, ct);
        var shares = Published(id, donor);
        var water = db.Set<FieldMediaWaterOrder>().Where(link => link.TenantId == id &&
            db.CampaignOrders.Any(o => o.TenantId == id && o.Id == link.OrderId && o.DonorId == donor && o.Status == CampaignOrderStatus.Settled));
        return await db.Set<FieldMediaFile>().AsNoTracking().Where(file => file.TenantId == id && file.MediaId == key
            && db.Set<FieldMedia>().Any(m => m.TenantId == id && m.Id == key && m.State == FieldMediaState.Published)
            && (shares.Any(link => link.MediaId == key) || water.Any(link => link.MediaId == key)))
            .Select(file => new MediaFileResult(file.Bytes, file.Mime)).SingleOrDefaultAsync(ct) ?? throw new KeyNotFoundException();
    }

    public async Task LogoutAsync(string? session, CancellationToken ct)
    {
        if (session?.Length != 64) return;
        var hash = Hash(session);
        await db.DonorAccessRequests.Where(x => x.SessionHash == hash).ExecuteUpdateAsync(s => s.SetProperty(x => x.SessionHash, (string?)null), ct);
    }
}
