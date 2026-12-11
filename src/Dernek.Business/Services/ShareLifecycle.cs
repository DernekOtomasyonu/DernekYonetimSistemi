using Dernek.Data.Persistence;
using Dernek.Domain.Entities;

namespace Dernek.Business.Services;

internal static class ShareLifecycle
{
    public static void Change(DernekDbContext db,CampaignShare share,CampaignShareStatus status,Guid actor,Guid changeId,string reason,bool initial=false)
    {
        if(!initial&&share.Status==status)return;
        db.CampaignShareEvents.Add(new(){TenantId=share.TenantId,Code=$"SHE-{Guid.NewGuid():N}",OrderId=share.OrderId,ShareId=share.Id,
            ChangeId=changeId,PreviousStatus=initial?null:share.Status,NewStatus=status,ActorId=actor,Reason=reason});
        share.Status=status;share.Revision=Guid.NewGuid();
    }
}
