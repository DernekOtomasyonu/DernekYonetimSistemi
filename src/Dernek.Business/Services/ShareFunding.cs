using Dernek.Data.Persistence;
using Dernek.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Dernek.Business.Services;

// Financial/document eligibility only. No physical suitability or operation starts are decided here.
internal static class ShareFunding
{
    private static async Task<bool> RulesAvailableAsync(DernekDbContext db,CampaignOrder order,CancellationToken ct)
    {
        var lines=await db.CampaignOrderLines.AsNoTracking().Include(x=>x.SpeciesRule).Include(x=>x.Price).Include(x=>x.Product)
            .Where(x=>x.TenantId==order.TenantId&&x.OrderId==order.Id).ToListAsync(ct);
        return lines.Count>0&&lines.All(x=>x.SpeciesRuleId.HasValue&&x.RuleCapacitySnapshot.HasValue&&x.SpeciesRule?.Status==SpeciesRuleStatus.Approved&&
            x.SpeciesRule.CapacityUnitsPerRecord==x.RuleCapacitySnapshot&&x.Price.ApprovalEvidenceId.HasValue&&x.Price.SpeciesRuleId==x.SpeciesRuleId&&
            x.Product.SpeciesRuleId==x.SpeciesRuleId&&x.Product.Enabled&&x.Price.Status==CampaignPriceStatus.Published);
    }
    private static async Task<bool> ReservationsValidAsync(DernekDbContext db,CampaignOrder order,DateTime now,CancellationToken ct)
    {
        var lines=await db.CampaignOrderLines.AsNoTracking().Where(x=>x.TenantId==order.TenantId&&x.OrderId==order.Id).ToListAsync(ct);
        var active=await db.CapacityReservations.AsNoTracking().Where(x=>x.TenantId==order.TenantId&&x.OrderId==order.Id&&x.Status==CapacityReservationStatus.Active&&x.ExpiresAtUtc>now).ToListAsync(ct);
        var units=await db.CampaignShares.CountAsync(x=>x.TenantId==order.TenantId&&x.OrderId==order.Id,ct);
        return lines.Count>0&&active.Count==lines.Count&&units==lines.Sum(x=>x.Quantity)&&lines.All(l=>active.Any(r=>r.OrderLineId==l.Id&&r.Units==l.Quantity));
    }
    public static async Task EnsureSaleReadyAsync(DernekDbContext db,CampaignOrder order,DateTime now,CancellationToken ct)
    {
        if(order.FundingIssue.HasValue||!await RulesAvailableAsync(db,order,ct))
            throw new InvalidOperationException("Onaylı kural ve fiyat snapshot'ı gerekir; eski taslaklar tahsilata açılamaz.");
        if(!await ReservationsValidAsync(db,order,now,ct))
            throw new InvalidOperationException("Geçerli rezervasyon bulunamadı.");
    }

    public static async Task ApplyPaymentAsync(DernekDbContext db,CampaignOrder order,Guid actor,DateTime now,CancellationToken ct)
    {
        if(order.Operation.AidKind!=CampaignAidKind.Qurbani)return;
        var validRules=await RulesAvailableAsync(db,order,ct);
        var validReservation=await ReservationsValidAsync(db,order,now,ct);
        if(order.FundingIssue.HasValue||!validRules||!validReservation)
        {
            order.FundingIssue??=validRules?ShareFundingIssue.ReservationExpired:ShareFundingIssue.RuleUnavailable;
            await ReleaseAndMarkAsync(db,order,actor,CampaignShareStatus.FundingIssue,now,"Payment requires capacity review",ct);
            return;
        }
        if(order.Status!=CampaignOrderStatus.Settled)return;
        var held=await db.CapacityReservations.Include(x=>x.Product).Where(x=>x.TenantId==order.TenantId&&x.OrderId==order.Id&&x.Status==CapacityReservationStatus.Active).ToListAsync(ct);
        foreach(var r in held){r.Status=CapacityReservationStatus.Converted;r.Revision=Guid.NewGuid();r.Product.Revision=Guid.NewGuid();}
        var units=await db.CampaignShares.Include(x=>x.ActiveProxy).Where(x=>x.TenantId==order.TenantId&&x.OrderId==order.Id).ToListAsync(ct);
        var change=Guid.NewGuid();
        foreach(var unit in units)
        {
            var valid=unit.ActiveProxy is {Status:ProxyAuthorizationStatus.Verified} doc&&(!doc.ValidUntilUtc.HasValue||doc.ValidUntilUtc>now);
            ShareLifecycle.Change(db,unit,valid?CampaignShareStatus.Eligible:CampaignShareStatus.Funded,actor,change,"Order fully collected; administrative status");
        }
        order.FundingIssue=null;
    }
    public static async Task ApplyRefundAsync(DernekDbContext db,CampaignOrder order,decimal net,Guid actor,DateTime now,CancellationToken ct)
    {
        if(order.Operation.AidKind!=CampaignAidKind.Qurbani)return;
        order.FundingIssue=net>0?ShareFundingIssue.RefundedCapacityReleased:null;
        await ReleaseAndMarkAsync(db,order,actor,net>0?CampaignShareStatus.FundingIssue:CampaignShareStatus.Draft,now,"Refund released capacity",ct);
    }
    private static async Task ReleaseAndMarkAsync(DernekDbContext db,CampaignOrder order,Guid actor,CampaignShareStatus status,DateTime now,string reason,CancellationToken ct)
    {
        var held=await db.CapacityReservations.Include(x=>x.Product).Where(x=>x.TenantId==order.TenantId&&x.OrderId==order.Id&&(x.Status==CapacityReservationStatus.Active||x.Status==CapacityReservationStatus.Converted)).ToListAsync(ct);
        foreach(var r in held){r.Status=r.Status==CapacityReservationStatus.Active&&r.ExpiresAtUtc<=now?CapacityReservationStatus.Expired:CapacityReservationStatus.Released;
            r.ReleasedAtUtc=now;r.ReleaseReason=reason;r.Revision=Guid.NewGuid();r.Product.Revision=Guid.NewGuid();}
        var units=await db.CampaignShares.Where(x=>x.TenantId==order.TenantId&&x.OrderId==order.Id).ToListAsync(ct);
        var change=Guid.NewGuid();foreach(var unit in units)ShareLifecycle.Change(db,unit,status,actor,change,reason);
    }
}
