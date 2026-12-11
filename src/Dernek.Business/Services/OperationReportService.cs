using System.Data;
using System.Globalization;
using System.Text;
using Dernek.Common.Enums;
using Dernek.Data.Persistence;
using Dernek.Data.Tenancy;
using Dernek.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Dernek.Business.Services;

public sealed record ReportFilter(DateTime FromUtc, DateTime UntilUtc, Guid? OperationId = null, Guid? SiteId = null);
public sealed record FundingTotal(CurrencyCode Currency, decimal Confirmed, decimal Refunded, decimal Pending)
{
    public decimal Net => Confirmed - Refunded;
}
public sealed record ReportIssue(Guid RecordId, string Kind, DateTime RecordedUtc);
public sealed record OperationReport(DateTime AsOfUtc, List<FundingTotal> Funding, int Orders, int ActiveAssignments, int ApprovedTasks,
    int DeliveredProjects, List<ReportIssue> Issues);
public sealed record ReportExportInput(Guid CommandId, ReportFilter Filter);
public sealed partial class OperationReportService(DernekDbContext db, ITenantContext tenant, ICurrentUserContext user)
{
    private async Task<(Guid Tenant, Guid Actor, Guid? Region)> ScopeAsync(CancellationToken ct)
    {
        var id = tenant.TenantId ?? throw new UnauthorizedAccessException();
        var actor = user.UserId ?? throw new UnauthorizedAccessException();
        await PermissionPolicy.EnsureAsync(db,id,actor,PermissionArea.Finance,ct);
        if (!await db.Tenants.AnyAsync(x => x.Id == id && x.Status == TenantStatus.Active,ct)) throw new UnauthorizedAccessException();
        var region = await db.TenantAccessProfiles.Where(x => x.TenantId == id && x.UserId == actor).Select(x => x.RegistryRegionId).SingleOrDefaultAsync(ct);
        return (id,actor,region);
    }

    public async Task<OperationReport> ReadAsync(ReportFilter filter, CancellationToken ct = default)
    {
        if (filter.FromUtc.Kind != DateTimeKind.Utc || filter.UntilUtc.Kind != DateTimeKind.Utc || filter.UntilUtc <= filter.FromUtc)
            throw new InvalidOperationException("Geçerli UTC tarih aralığı gereklidir.");
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead,ct);
        var (id,_,region) = await ScopeAsync(ct);
        var ops = db.CampaignOperations.Where(o => o.TenantId == id && (region == null || o.RegionId == region) && (filter.OperationId == null || o.Id == filter.OperationId));
        var orders = db.CampaignOrders.Where(o => o.TenantId == id && ops.Any(c => c.Id == o.OperationId));
        var field = db.Set<OperationFieldTask>().Where(t => t.TenantId == id && ops.Any(o => o.Id == t.OperationId) && (filter.SiteId == null || t.SiteId == filter.SiteId));
        // Tahsilat sipariş düzeyindedir. Saha filtresi varken yalnız açıkça sahaya bağlı proje siparişleri alınır.
        if (filter.SiteId.HasValue) orders = orders.Where(o => db.Set<WaterProject>().Any(w => w.TenantId == id && w.Id == o.WaterProjectId && w.SiteId == filter.SiteId));
        var payments = db.CampaignOrderPayments.Where(p => p.TenantId == id && orders.Any(o => o.Id == p.OrderId));
        var from = filter.FromUtc; var until = filter.UntilUtc;
        var confirmed = await payments.Where(p => p.Donation.Status == DonationStatus.Approved && p.Donation.ConfirmedAtUtc >= from && p.Donation.ConfirmedAtUtc < until)
            .GroupBy(p => p.Donation.Currency).Select(g => new { Currency = g.Key, Amount = g.Sum(p => p.Donation.Amount) }).ToDictionaryAsync(x => x.Currency,x => x.Amount,ct);
        var pending = await payments.Where(p => p.Donation.Status == DonationStatus.PendingReconciliation && p.CreatedAtUtc >= from && p.CreatedAtUtc < until)
            .GroupBy(p => p.Donation.Currency).Select(g => new { Currency = g.Key, Amount = g.Sum(p => p.Donation.Amount) }).ToDictionaryAsync(x => x.Currency,x => x.Amount,ct);
        var refunds = await db.CampaignOrderRefunds.Where(r => r.TenantId == id && r.Status == OrderRefundStatus.Confirmed && orders.Any(o=>o.Id==r.Payment.OrderId)
            && r.CashflowEntry.ConfirmedAtUtc >= from && r.CashflowEntry.ConfirmedAtUtc < until)
            .GroupBy(r => r.CashflowEntry.Currency).Select(g => new { Currency = g.Key, Amount = g.Sum(r => r.CashflowEntry.Amount) }).ToDictionaryAsync(x=>x.Currency,x=>x.Amount,ct);
        var funding = confirmed.Keys.Union(pending.Keys).Union(refunds.Keys).Order().Select(k=>new FundingTotal(k,confirmed.GetValueOrDefault(k),refunds.GetValueOrDefault(k),pending.GetValueOrDefault(k))).ToList();
        var issues = await orders.Where(o => o.FundingIssue != null).OrderBy(o=>o.CreatedAtUtc).Take(100)
            .Select(o=>new ReportIssue(o.Id,"FUNDING_REVIEW",o.CreatedAtUtc)).ToListAsync(ct);
        issues.AddRange(await field.Where(t=>t.GrantId!=null && t.State!=FieldTaskState.Cancelled && t.State!=FieldTaskState.Approved &&
            db.Set<FieldStaffGrant>().Any(g=>g.TenantId==id && g.Id==t.GrantId && g.RevokedAtUtc!=null)).OrderBy(t=>t.CreatedAtUtc).Take(100)
            .Select(t=>new ReportIssue(t.Id,"ASSIGNMENT_REVOKED",t.CreatedAtUtc)).ToListAsync(ct));
        issues.AddRange(await db.CampaignAnimals.Where(a=>a.TenantId==id && a.Unavailable && ops.Any(o=>o.Id==a.OperationId) && (filter.SiteId==null||a.SiteId==filter.SiteId)
            && db.Set<CampaignGroupMember>().Any(m=>m.TenantId==id && m.AnimalId==a.Id && m.Active)).OrderBy(a=>a.CreatedAtUtc).Take(100)
            .Select(a=>new ReportIssue(a.Id,"GROUP_MEMBER_UNAVAILABLE",a.CreatedAtUtc)).ToListAsync(ct));
        issues.AddRange(await db.Set<FieldMedia>().Where(m=>m.TenantId==id && m.State==FieldMediaState.Failed && field.Any(t=>t.Id==m.TaskId)).OrderBy(m=>m.CreatedAtUtc).Take(100)
            .Select(m=>new ReportIssue(m.Id,"MEDIA_PROCESSING_FAILED",m.CreatedAtUtc)).ToListAsync(ct));
        var assignments = await db.Set<CampaignAllocationItem>().CountAsync(a => a.TenantId == id && a.Committed && ops.Any(o=>o.Id==a.OperationId) &&
            (filter.SiteId==null || db.Set<CampaignAnimalSlot>().Any(s=>s.TenantId==id && s.Id==a.SlotId && db.CampaignAnimals.Any(n=>n.TenantId==id && n.Id==s.AnimalId && n.SiteId==filter.SiteId))),ct);
        var approved = await db.Set<OperationTaskEvent>().CountAsync(e=>e.TenantId==id && e.State==FieldTaskState.Approved && e.CreatedAtUtc>=from && e.CreatedAtUtc<until && field.Any(t=>t.Id==e.TaskId),ct);
        var delivered = await db.Set<WaterProjectDecision>().CountAsync(d=>d.TenantId==id && d.Status==WaterProjectStatus.Delivered && d.CreatedAtUtc>=from && d.CreatedAtUtc<until
            && db.Set<WaterProject>().Any(w=>w.TenantId==id && w.Id==d.WaterProjectId && ops.Any(o=>o.Id==w.OperationId) && (filter.SiteId==null||w.SiteId==filter.SiteId)),ct);
        var count = await orders.CountAsync(o=>o.CreatedAtUtc>=from && o.CreatedAtUtc<until,ct);
        await tx.CommitAsync(ct);
        return new(DateTime.UtcNow,funding,count,assignments,approved,delivered,issues);
    }

    public async Task<Guid> ExportAsync(ReportExportInput input,CancellationToken ct=default)
    {
        var (id,actor,region)=await ScopeAsync(ct);
        if(input.CommandId==Guid.Empty)throw new InvalidOperationException("İşlem referansı gerekli.");
        var exports=db.Set<OperationReportExport>();
        var prior=await exports.AsNoTracking().SingleOrDefaultAsync(x=>x.TenantId==id && x.Id==input.CommandId,ct);
        var f=input.Filter;
        if(prior!=null)
        {
            if(prior.Code.StartsWith("EXP-") && prior.OwnerId==actor && prior.RegionId==region && prior.OperationId==f.OperationId && prior.SiteId==f.SiteId &&
                prior.FromUtc==f.FromUtc && prior.UntilUtc==f.UntilUtc && prior.ExpiresUtc>DateTime.UtcNow)return prior.Id;
            throw new InvalidOperationException("Dışa aktarım referansı kullanılmış.");
        }
        var report=await ReadAsync(f,ct);
        var csv=new StringBuilder("currency,confirmed,refunded,net,pending\r\n");
        foreach(var line in report.Funding)csv.Append(CultureInfo.InvariantCulture,$"{line.Currency},{line.Confirmed:F2},{line.Refunded:F2},{line.Net:F2},{line.Pending:F2}\r\n");
        exports.Add(new OperationReportExport{Id=input.CommandId,Code=$"EXP-{input.CommandId:N}",TenantId=id,OwnerId=actor,RegionId=region,OperationId=f.OperationId,
            SiteId=f.SiteId,FromUtc=f.FromUtc,UntilUtc=f.UntilUtc,ExpiresUtc=DateTime.UtcNow.AddHours(1),Content=Encoding.UTF8.GetBytes(csv.ToString())});
        AuditHelper.Append(db,tenant,user,$"Fonlama raporu dışa aktarıldı ({input.CommandId})","Raporlar");
        try {await db.SaveChangesAsync(ct);}catch{db.ChangeTracker.Clear();throw;}
        return input.CommandId;
    }

    public async Task<byte[]> DownloadAsync(Guid key,CancellationToken ct)
    {
        var(id,actor,region)=await ScopeAsync(ct);
        return await db.Set<OperationReportExport>().AsNoTracking().Where(x=>x.TenantId==id && x.Code.StartsWith("EXP-") && x.OwnerId==actor && x.RegionId==region && x.Id==key && x.ExpiresUtc>DateTime.UtcNow)
            .Select(x=>x.Content).SingleOrDefaultAsync(ct)??throw new KeyNotFoundException();
    }
}
