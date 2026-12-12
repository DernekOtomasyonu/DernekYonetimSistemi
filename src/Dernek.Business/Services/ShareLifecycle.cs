using Dernek.Data.Persistence;
using Dernek.Domain.Entities;

namespace Dernek.Business.Services;

internal static class ShareLifecycle
{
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
