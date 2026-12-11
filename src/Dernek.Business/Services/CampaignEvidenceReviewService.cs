using Dernek.Data.Persistence;
using Dernek.Data.Tenancy;
using Dernek.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Dernek.Common.Enums;

namespace Dernek.Business.Services;

public sealed record CampaignEvidenceInput(Guid CommandId,Guid OperationId,Guid EvidenceId,string Reference);
public sealed record CampaignEvidenceDecision(Guid Revision,Guid ReviewEvidenceId,bool Accepted);

public sealed class CampaignEvidenceReviewService(DernekDbContext db,ITenantContext tenant,ICurrentUserContext user)
{
    private async Task<(Guid Tenant,Guid Actor)> Scope(CancellationToken ct)
    {
        var id=tenant.TenantId??throw new UnauthorizedAccessException();
        var actor=user.UserId??throw new UnauthorizedAccessException();
        await PermissionPolicy.EnsureAsync(db,id,actor,PermissionArea.Finance,ct);
        if(!await db.Tenants.AnyAsync(x=>x.Id==id&&x.Status==TenantStatus.Active,ct))throw new UnauthorizedAccessException();
        return(id,actor);
    }
    public async Task<List<CampaignEvidenceReview>> ListAsync(CancellationToken ct=default)
    {
        var(id,_)=await Scope(ct);
        return await db.CampaignEvidenceReviews.AsNoTracking().Where(x=>x.TenantId==id).OrderByDescending(x=>x.CreatedAtUtc).ToListAsync(ct);
    }
    public async Task<Guid> CreateAsync(CampaignEvidenceInput input,CancellationToken ct=default)
    {
        var(id,actor)=await Scope(ct);
        var reference=input.Reference?.Trim()??"";
        if(input.CommandId==Guid.Empty||reference.Length is <1 or >120)throw new InvalidOperationException("Geçerli arşiv referansı giriniz.");
        var prior=await db.CampaignEvidenceReviews.AsNoTracking().SingleOrDefaultAsync(x=>x.TenantId==id&&x.Id==input.CommandId,ct);
        if(prior is not null)
        {
            if(prior.CreatedBy!=actor||prior.OperationId!=input.OperationId||prior.EvidenceId!=input.EvidenceId||prior.Reference!=reference)throw new InvalidOperationException("İşlem referansı kullanılmış.");
            return prior.Id;
        }
        if(!await db.CampaignOperations.AnyAsync(x=>x.TenantId==id&&x.Id==input.OperationId,ct)||
           !await db.EvidenceDocuments.AnyAsync(x=>x.TenantId==id&&x.Id==input.EvidenceId,ct))throw new KeyNotFoundException();
        db.CampaignEvidenceReviews.Add(new(){Id=input.CommandId,TenantId=id,Code=$"CER-{input.CommandId:N}",OperationId=input.OperationId,EvidenceId=input.EvidenceId,Reference=reference,CreatedBy=actor});
        await Save("Kampanya arşiv incelemesi oluşturuldu",ct);
        return input.CommandId;
    }
    public async Task ReviewAsync(Guid key,CampaignEvidenceDecision input,CancellationToken ct=default)
    {
        var(id,actor)=await Scope(ct);
        var row=await db.CampaignEvidenceReviews.SingleOrDefaultAsync(x=>x.TenantId==id&&x.Id==key,ct)??throw new KeyNotFoundException();
        if(row.Revision!=input.Revision||row.Status!=CampaignEvidenceReviewStatus.Pending||row.CreatedBy==actor)throw new InvalidOperationException("Bağımsız ve güncel inceleme gerekli.");
        if(!await db.EvidenceDocuments.AnyAsync(x=>x.TenantId==id&&x.Id==input.ReviewEvidenceId,ct))throw new KeyNotFoundException();
        row.Status=input.Accepted?CampaignEvidenceReviewStatus.Reviewed:CampaignEvidenceReviewStatus.Rejected;
        row.ReviewEvidenceId=input.ReviewEvidenceId;row.ReviewedBy=actor;row.ReviewedAtUtc=DateTime.UtcNow;row.Revision=Guid.NewGuid();
        await Save("Kampanya arşiv incelemesi kaydedildi",ct);
    }
    private async Task Save(string action,CancellationToken ct)
    {
        AuditHelper.Append(db,tenant,user,action,"Kampanya Yönetimi");
        try{await db.SaveChangesAsync(ct);}catch(DbUpdateException){db.ChangeTracker.Clear();throw;}
    }
}
