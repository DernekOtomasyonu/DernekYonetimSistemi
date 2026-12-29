using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Dernek.Common.Constants;
using Dernek.Common.Enums;
using Dernek.Data.Persistence;
using Dernek.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Dernek.Business.Services;

public sealed record DonorOrderView(string Campaign, string Code, decimal Total, CurrencyCode Currency, CampaignOrderStatus Status,
    Guid Id, CampaignAidKind Kind, string? Country, string? Region, decimal Confirmed, decimal Pending, decimal Refunded,
    bool RefundPending, ShareFundingIssue? FundingIssue, string? Certificate);
public sealed record DonorShareView(string Order, int Unit, CampaignShareStatus Status, List<Guid> Media,
    string? AnimalTag, int? AnimalSlot, Guid OrderId, string ShareCode, string Product, decimal UnitAmount,
    bool VerifiedProxy, FieldTaskState? FieldStatus);
public sealed record DonorWaterView(string OrderCode, string Project, WaterProjectStatus Status, List<string> ApprovedStages, List<Guid> Media);
public sealed record DonorGroupView(string Reference, int[] Numbers, decimal Amount);
public sealed record DonorQurbaniView(string Certificate, string Country, string Region, QurbaniPeriod Period, QurbaniType Type,
    int Shares, decimal Amount, DonationStatus Payment, SlaughterStatus Status, List<DonorGroupView> Groups);
public sealed record DonorActivity(List<DonorOrderView> Orders, List<DonorShareView> Shares, List<DonorWaterView> Water,
    List<DonorQurbaniView> Direct);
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
        // Açık bir portal oturumunda tarayıcıda kalmış başka bir bağışçı çerezine geçilemez.
        if (principal.Identity?.IsAuthenticated == true)
        {
            if (!principal.IsInRole(AppRoles.Member) ||
                !Guid.TryParse(principal.FindFirstValue(AppClaims.TenantId), out var id) ||
                !Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var actor))
                throw new UnauthorizedAccessException();
            var member = await PermissionPolicy.MemberAccount(db, id, actor).Select(m => (Guid?)m.Id)
                .SingleOrDefaultAsync(ct) ?? throw new UnauthorizedAccessException();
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

    public async Task<DonorActivity> ReadAsync(ClaimsPrincipal principal, string? session, CancellationToken ct = default)
    {
        var (id, donor) = await OwnerAsync(principal, session, ct);
        if (donor == Guid.Empty) return new([], [], [], []);
        var ownerOrders = db.CampaignOrders.AsNoTracking().Where(o => o.TenantId == id && o.DonorId == donor);
        var summaries = await ownerOrders.OrderByDescending(o => o.CreatedAtUtc).Select(o => new
        {
            o.Id, o.Code, o.TotalAmount, o.Currency, o.Status, o.FundingIssue, o.Operation.AidKind,
            o.Operation.Campaign.Title, o.Operation.Campaign.Country, o.Operation.Campaign.Region
        }).ToListAsync(ct);
        var invalidRecords = QurbaniIssue.InvalidIds(db, id);
        var payments = await db.CampaignOrderPayments.AsNoTracking().Where(p => p.TenantId == id && p.Order.DonorId == donor &&
            p.Donation.DonorId == donor).Select(p => new { p.OrderId, p.Donation.Amount, p.Donation.Status,
                Certificate = db.QurbaniRecords.Where(q => q.TenantId == id && q.Id == p.Donation.QurbaniRecordId && !invalidRecords.Contains(q.Id))
                    .Select(q => q.CertificateNo).SingleOrDefault() }).ToListAsync(ct);
        var refunds = await db.CampaignOrderRefunds.AsNoTracking().Where(r => r.TenantId == id && r.Payment.Order.DonorId == donor)
            .Select(r => new { r.Payment.OrderId, r.Status, r.CashflowEntry.Amount }).ToListAsync(ct);
        var paid = payments.ToLookup(p => p.OrderId);
        var returned = refunds.ToLookup(r => r.OrderId);
        var orders = summaries.Select(o =>
        {
            var refunded = returned[o.Id].Where(r => r.Status == OrderRefundStatus.Confirmed).Sum(r => r.Amount);
            return new DonorOrderView(o.Title, o.Code, o.TotalAmount, o.Currency, o.Status, o.Id, o.AidKind, o.Country, o.Region,
                paid[o.Id].Where(p => p.Status == DonationStatus.Approved).Sum(p => p.Amount) - refunded,
                paid[o.Id].Where(p => p.Status == DonationStatus.PendingReconciliation).Sum(p => p.Amount), refunded,
                returned[o.Id].Any(r => r.Status == OrderRefundStatus.Pending), o.FundingIssue,
                paid[o.Id].Select(p => p.Certificate).FirstOrDefault(c => c != null));
        }).ToList();

        var shares = await ShareLifecycle.DetailsAsync(db, id,
            db.CampaignShares.AsNoTracking().Where(s => s.TenantId == id && s.Order.DonorId == donor), true, ct);
        var water = await (from order in db.CampaignOrders.AsNoTracking().AsSplitQuery()
            join project in db.Set<WaterProject>() on new { order.TenantId, Id = order.WaterProjectId } equals new { project.TenantId, Id = (Guid?)project.Id }
            join erp in db.ProjectEvents on new { project.TenantId, Id = project.ProjectEventId } equals new { erp.TenantId, erp.Id }
            where order.TenantId == id && order.DonorId == donor && order.Status == CampaignOrderStatus.Settled
            select new DonorWaterView(order.Code, erp.Title, project.Status,
                db.Set<WaterStage>().Where(x => x.TenantId == id && x.WaterProjectId == project.Id && x.ApprovedAtUtc != null)
                    .OrderBy(x => x.DueUtc).Select(x => x.Title).ToList(),
                db.Set<FieldMediaWaterOrder>().Where(x => x.TenantId == id && x.OrderId == order.Id &&
                    db.Set<FieldMedia>().Any(m => m.TenantId == id && m.Id == x.MediaId && m.State == FieldMediaState.Published))
                    .Select(x => x.MediaId).ToList())).ToListAsync(ct);
        return new(orders, shares, water, await DirectAsync(id, donor, invalidRecords, ct));
    }

    private async Task<List<DonorQurbaniView>> DirectAsync(Guid id, Guid donor, IQueryable<Guid> invalidRecords, CancellationToken ct)
    {
        // Yalnız bu bağışçının tekil mali bağlantısı. Aynı isim veya serbest grup adıyla kimlik eşlenmez.
        var direct = await (from d in db.Donations.AsNoTracking()
            join q in db.QurbaniRecords on new { d.TenantId, Id = d.QurbaniRecordId } equals new { q.TenantId, Id = (Guid?)q.Id }
            where d.TenantId == id && d.DonorId == donor && d.Status != DonationStatus.Cancelled &&
                !invalidRecords.Contains(q.Id) &&
                !db.CampaignOrderPayments.Any(p => p.TenantId == id && p.DonationId == d.Id)
            orderby q.CreatedAtUtc descending
            select new { q.Id, q.CertificateNo, q.Country, q.Region, q.Period, q.QurbaniType, q.Shares, q.AmountTry,
                Payment = d.Status, q.SlaughterStatus }).ToListAsync(ct);
        if (direct.Count == 0) return [];
        var keys = direct.Select(x => x.Id).ToArray();
        var rows = await db.Set<QurbaniShareGroupMember>().AsNoTracking()
            .Where(m => m.TenantId == id && keys.Contains(m.QurbaniRecordId))
            .Select(m => new { m.QurbaniRecordId, m.GroupId, m.ShareNumber }).ToListAsync(ct);
        var byRecord = rows.ToLookup(m => m.QurbaniRecordId);
        return direct.Select(q =>
        {
            var split = new QurbaniSplit(q.AmountTry, q.Shares);
            var groups = byRecord[q.Id].Where(m => m.ShareNumber >= 1 && m.ShareNumber <= q.Shares)
                .GroupBy(m => m.GroupId).OrderBy(g => g.Min(m => m.ShareNumber))
                .Select(g => new DonorGroupView(g.Key.ToString("N")[..8].ToUpperInvariant(),
                    g.Select(m => m.ShareNumber).Order().ToArray(), g.Sum(m => split.AmountFor(m.ShareNumber)))).ToList();
            return new DonorQurbaniView(q.CertificateNo, q.Country, q.Region, q.Period, q.QurbaniType, q.Shares, q.AmountTry,
                q.Payment, q.SlaughterStatus, groups);
        }).ToList();
    }

    public async Task<MediaFileResult> ReadMediaAsync(ClaimsPrincipal principal, string? session, Guid key, CancellationToken ct)
    {
        var (id, donor) = await OwnerAsync(principal, session, ct);
        var shares = ShareLifecycle.Published(db, id).Where(link => db.CampaignShares.Any(s =>
            s.TenantId == id && s.Id == link.ShareId && s.Order.DonorId == donor));
        var water = db.Set<FieldMediaWaterOrder>().Where(link => link.TenantId == id &&
            db.CampaignOrders.Any(o => o.TenantId == id && o.Id == link.OrderId && o.DonorId == donor && o.Status == CampaignOrderStatus.Settled));
        var visible = db.Set<FieldMediaFile>().AsNoTracking().Where(file => file.TenantId == id && file.MediaId == key
            && db.Set<FieldMedia>().Any(m => m.TenantId == id && m.Id == key && m.State == FieldMediaState.Published)
            && (shares.Any(link => link.MediaId == key) || water.Any(link => link.MediaId == key)));
        return await FieldMediaService.VerifiedFileAsync(visible, ct);
    }

    public async Task LogoutAsync(string? session, CancellationToken ct)
    {
        if (session?.Length != 64) return;
        var hash = Hash(session);
        await db.DonorAccessRequests.Where(x => x.SessionHash == hash).ExecuteUpdateAsync(s => s.SetProperty(x => x.SessionHash, (string?)null), ct);
    }
}
