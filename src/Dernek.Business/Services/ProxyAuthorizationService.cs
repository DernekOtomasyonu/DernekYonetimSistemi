using System.Security.Cryptography;
using System.Text.Json;
using Dernek.Common.Enums;
using Dernek.Data.Persistence;
using Dernek.Data.Tenancy;
using Dernek.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Dernek.Business.Services;

public sealed record ProxyInput(Guid CommandId,Guid OrderRevision,List<Guid> ShareIds,Guid EvidenceId,string GrantorReference,
    ProxyAuthorizationKind Kind,string ScopeText,DateTime GrantedAtUtc,DateTime? ValidUntilUtc);
public sealed record ProxyReviewInput(Guid Revision,Guid EvidenceId,bool Approve,string Reason);
public sealed record ProxyRevokeInput(Guid Revision,string Reason,Guid? EvidenceId=null);
public sealed record ShareUnitRow(Guid Id,string Code,string Product,int UnitNumber,Guid? ActiveProxyId,bool ValidCoverage,CampaignShareStatus Status=CampaignShareStatus.Draft,bool ReservationExpired=false);
public sealed record ProxyRow(Guid Id,string Code,ProxyAuthorizationKind Kind,ProxyAuthorizationStatus Status,DateTime GrantedAtUtc,DateTime? ValidUntilUtc,
    int UnitCount,Guid Revision,bool Expired,string GrantorReference,string ScopeText);
public sealed record ProxyData(Guid OrderRevision,CampaignOrderStatus OrderStatus,List<ShareUnitRow> Units,List<ProxyRow> Proxies);

public sealed class ProxyAuthorizationService(DernekDbContext db,ITenantContext tenant,ICurrentUserContext user)
{
    private async Task<(Guid Tenant,Guid Actor)> ScopeAsync(bool review,CancellationToken ct)
    {
        var id=tenant.TenantId??throw new UnauthorizedAccessException();var actor=user.UserId??throw new UnauthorizedAccessException();
        await PermissionPolicy.EnsureAsync(db,id,actor,PermissionArea.Finance,ct);
        if(review)await PermissionPolicy.EnsureAsync(db,id,actor,PermissionArea.Compliance,ct);
        if(!await db.Tenants.AnyAsync(x=>x.Id==id&&x.Status==TenantStatus.Active,ct))throw new UnauthorizedAccessException();
        return(id,actor);
    }
    private async Task<CampaignOrder> OrderAsync(Guid id,Guid orderId,CancellationToken ct,bool tracking=true)
    {
        var query=tracking?db.CampaignOrders.AsQueryable():db.CampaignOrders.AsNoTracking();
        var order=await query.Include(x=>x.Operation).SingleOrDefaultAsync(x=>x.TenantId==id&&x.Id==orderId,ct)??throw new KeyNotFoundException();
        if(order.Operation.AidKind!=CampaignAidKind.Qurbani)throw new InvalidOperationException("Bu siparişte vekâlet kapsamı kullanılmaz.");
        return order;
    }
    private async Task EvidenceAsync(Guid id,Guid evidence,CancellationToken ct)
    {if(!await db.EvidenceDocuments.AnyAsync(x=>x.TenantId==id&&x.Id==evidence,ct))throw new InvalidOperationException("Geçerli arşiv belgesi gereklidir.");}
    private async Task SaveAsync(CampaignOrder order,Guid actor,OperationEventKind kind,string description,CancellationToken ct)
    {
        order.Revision=Guid.NewGuid();
        OperationOutbox.Append(db,order.TenantId,actor,order.Id,order.Revision,kind);
        AuditHelper.Append(db,tenant,user,$"{order.Id} {description}","Vekâlet Kayıtları");
        try{await db.SaveChangesAsync(ct);}catch(DbUpdateException){db.ChangeTracker.Clear();throw;}
    }

    public async Task<ProxyData> ListAsync(Guid orderId,CancellationToken ct=default)
    {
        var(id,_)=await ScopeAsync(false,ct);var order=await OrderAsync(id,orderId,ct,false);var now=DateTime.UtcNow;
        var units=await db.CampaignShares.AsNoTracking().Where(x=>x.TenantId==id&&x.OrderId==orderId).OrderBy(x=>x.OrderLineId).ThenBy(x=>x.UnitNumber)
            .Select(x=>new ShareUnitRow(x.Id,x.Code,x.OrderLine.ProductTitle,x.UnitNumber,x.ActiveProxyId,x.ActiveProxy!=null&&x.ActiveProxy.Status==ProxyAuthorizationStatus.Verified&&
                (x.ActiveProxy.ValidUntilUtc==null||x.ActiveProxy.ValidUntilUtc>now)&&order.Status!=CampaignOrderStatus.Cancelled,x.Status==CampaignShareStatus.Eligible&&(x.ActiveProxy==null||x.ActiveProxy.Status!=ProxyAuthorizationStatus.Verified||x.ActiveProxy.ValidUntilUtc!=null&&x.ActiveProxy.ValidUntilUtc<=now)?CampaignShareStatus.Funded:x.Status,db.CapacityReservations.Any(r=>r.TenantId==id&&r.OrderLineId==x.OrderLineId&&r.Status==CapacityReservationStatus.Active&&r.ExpiresAtUtc<=now))).ToListAsync(ct);
        var proxies=await db.ProxyAuthorizations.AsNoTracking().Where(x=>x.TenantId==id&&x.OrderId==orderId).OrderByDescending(x=>x.CreatedAtUtc)
            .Select(x=>new ProxyRow(x.Id,x.Code,x.Kind,x.Status,x.GrantedAtUtc,x.ValidUntilUtc,db.ProxyShares.Count(s=>s.TenantId==id&&s.ProxyId==x.Id),
                x.Revision,x.ValidUntilUtc!=null&&x.ValidUntilUtc<=now,x.GrantorReference,x.ScopeText)).ToListAsync(ct);
        return new(order.Revision,order.Status,units,proxies);
    }

    public async Task PrepareUnitsAsync(Guid orderId,Guid revision,CancellationToken ct=default)
    {
        var(id,actor)=await ScopeAsync(false,ct);var order=await OrderAsync(id,orderId,ct);
        if(order.Status==CampaignOrderStatus.Cancelled||order.Operation.Status==CampaignOperationStatus.Closed)throw new InvalidOperationException("Kapalı siparişte birim hazırlanamaz.");
        var lines=await db.CampaignOrderLines.AsNoTracking().Where(x=>x.TenantId==id&&x.OrderId==orderId).ToListAsync(ct);
        if(lines.Count==0||lines.Any(x=>x.ProductKind!=CampaignProductKind.FixedContribution)||lines.Sum(x=>(long)x.Quantity)>50000)
            throw new InvalidOperationException("Geçerli sabit pay satırları gereklidir (en fazla 50.000 birim).");
        var existing=await db.CampaignShares.AsNoTracking().Where(x=>x.TenantId==id&&x.OrderId==orderId).ToListAsync(ct);
        if(existing.Count>0)
        {
            if(existing.Count==lines.Sum(x=>x.Quantity)&&lines.All(l=>existing.Count(x=>x.OrderLineId==l.Id&&x.UnitNumber>=1&&x.UnitNumber<=l.Quantity)==l.Quantity))return;
            throw new InvalidOperationException("Birim kayıtları sipariş satırlarıyla tutarsız; inceleme gerekir.");
        }
        if(order.Revision!=revision)throw new InvalidOperationException("Sipariş değişmiş.");
        var change=Guid.NewGuid();
        foreach(var line in lines)
            for(var i=1;i<=line.Quantity;i++)
            {
                var unit=new CampaignShare{TenantId=id,Code=$"UNIT-{Guid.NewGuid():N}",OrderId=orderId,OrderLineId=line.Id,UnitNumber=i};
                db.CampaignShares.Add(unit);ShareLifecycle.Change(db,unit,CampaignShareStatus.Draft,actor,change,"Identity prepared",true);
            }
        await SaveAsync(order,actor,OperationEventKind.ShareUnitsPrepared,"taslak birim kimlikleri hazırlandı",ct);
    }

    public async Task<Guid> CreateAsync(Guid orderId,ProxyInput input,CancellationToken ct=default)
    {
        var(id,actor)=await ScopeAsync(false,ct);var order=await OrderAsync(id,orderId,ct);
        if(input.CommandId==Guid.Empty||input.ShareIds is null||input.ShareIds.Count is <1 or >5000||input.ShareIds.Distinct().Count()!=input.ShareIds.Count||
            !Enum.IsDefined(input.Kind)||string.IsNullOrWhiteSpace(input.GrantorReference)||input.GrantorReference.Trim().Length>200||
            string.IsNullOrWhiteSpace(input.ScopeText)||input.ScopeText.Trim().Length>500||input.GrantedAtUtc.Kind!=DateTimeKind.Utc||input.GrantedAtUtc>DateTime.UtcNow||
            input.ValidUntilUtc is { } until&&(until.Kind!=DateTimeKind.Utc||until<=input.GrantedAtUtc))
            throw new InvalidOperationException("Belge kapsamı, tarih ve birim seçimi geçerli olmalıdır.");
        var hash=Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new{orderId,ShareIds=input.ShareIds.Order().ToArray(),input.EvidenceId,
            Grantor=input.GrantorReference.Trim(),input.Kind,Scope=input.ScopeText.Trim(),input.GrantedAtUtc,input.ValidUntilUtc})));
        var prior=await db.ProxyAuthorizations.AsNoTracking().SingleOrDefaultAsync(x=>x.TenantId==id&&x.Id==input.CommandId,ct);
        if(prior is not null){if(prior.OrderId!=orderId||prior.CreatedBy!=actor||prior.CreationHash!=hash)throw new InvalidOperationException("İşlem referansı kullanılmış.");return prior.Id;}
        if(order.Revision!=input.OrderRevision||order.Status==CampaignOrderStatus.Cancelled||order.Operation.Status==CampaignOperationStatus.Closed)
            throw new InvalidOperationException("Sipariş güncel ve açık olmalıdır.");
        await EvidenceAsync(id,input.EvidenceId,ct);
        if(await db.CampaignShares.CountAsync(x=>x.TenantId==id&&x.OrderId==orderId&&input.ShareIds.Contains(x.Id),ct)!=input.ShareIds.Count)
            throw new InvalidOperationException("Birimler aynı siparişe ait olmalıdır.");
        var row=new ProxyAuthorization{Id=input.CommandId,TenantId=id,Code=$"VKL-{input.CommandId:N}",OrderId=orderId,EvidenceId=input.EvidenceId,
            GrantorReference=input.GrantorReference.Trim(),Kind=input.Kind,ScopeText=input.ScopeText.Trim(),GrantedAtUtc=input.GrantedAtUtc,ValidUntilUtc=input.ValidUntilUtc,
            CreatedBy=actor,CreationHash=hash,Status=ProxyAuthorizationStatus.Pending};
        db.ProxyAuthorizations.Add(row);
        db.ProxyShares.AddRange(input.ShareIds.Select(share=>new ProxyShare{TenantId=id,Code=$"VKS-{Guid.NewGuid():N}",OrderId=orderId,ProxyId=row.Id,ShareId=share}));
        await SaveAsync(order,actor,OperationEventKind.ProxyCreated,"vekâlet belgesi inceleme için kaydedildi",ct);return row.Id;
    }

    public async Task ReviewAsync(Guid orderId,Guid proxyId,ProxyReviewInput input,CancellationToken ct=default)
    {
        var(id,actor)=await ScopeAsync(true,ct);var order=await OrderAsync(id,orderId,ct);
        var row=await db.ProxyAuthorizations.SingleOrDefaultAsync(x=>x.TenantId==id&&x.OrderId==orderId&&x.Id==proxyId,ct)??throw new KeyNotFoundException();
        if(row.Revision!=input.Revision||row.Status!=ProxyAuthorizationStatus.Pending||row.CreatedBy==actor||order.Status==CampaignOrderStatus.Cancelled||
           order.Operation.Status==CampaignOperationStatus.Closed||string.IsNullOrWhiteSpace(input.Reason)||input.Reason.Length>500)
            throw new InvalidOperationException("Güncel belge bağımsız yönetici incelemesi gerektirir.");
        await EvidenceAsync(id,input.EvidenceId,ct);await EvidenceAsync(id,row.EvidenceId,ct);
        if(input.Approve)
        {
            if(row.ValidUntilUtc<=DateTime.UtcNow)throw new InvalidOperationException("Belgenin geçerlilik süresi dolmuş.");
            var units=await db.ProxyShares.Where(x=>x.TenantId==id&&x.OrderId==orderId&&x.ProxyId==proxyId).Select(x=>x.Share).ToListAsync(ct);
            if(units.Count==0||units.Any(x=>x.ActiveProxyId.HasValue))throw new InvalidOperationException("Birimlerin etkin vekâlet kaydı önce iptal edilmelidir.");
            var change=Guid.NewGuid();foreach(var unit in units){unit.ActiveProxyId=proxyId;unit.Revision=Guid.NewGuid();if(unit.Status==CampaignShareStatus.Funded)ShareLifecycle.Change(db,unit,CampaignShareStatus.Eligible,actor,change,"Verified document coverage");}
        }
        row.Status=input.Approve?ProxyAuthorizationStatus.Verified:ProxyAuthorizationStatus.Rejected;row.ReviewedBy=actor;row.ReviewedAtUtc=DateTime.UtcNow;
        row.ReviewEvidenceId=input.EvidenceId;row.ReviewReason=input.Reason.Trim();row.Revision=Guid.NewGuid();
        await SaveAsync(order,actor,OperationEventKind.ProxyReviewed,"vekâlet incelemesi kaydedildi",ct);
    }

    public async Task RevokeAsync(Guid orderId,Guid proxyId,ProxyRevokeInput input,CancellationToken ct=default)
    {
        var(id,actor)=await ScopeAsync(true,ct);var order=await OrderAsync(id,orderId,ct);
        var row=await db.ProxyAuthorizations.SingleOrDefaultAsync(x=>x.TenantId==id&&x.OrderId==orderId&&x.Id==proxyId,ct)??throw new KeyNotFoundException();
        if(row.Status==ProxyAuthorizationStatus.Revoked)return;
        if(row.Revision!=input.Revision||row.Status is not(ProxyAuthorizationStatus.Pending or ProxyAuthorizationStatus.Verified)||
           string.IsNullOrWhiteSpace(input.Reason)||input.Reason.Length>500)
            throw new InvalidOperationException("Geçerli iptal gerekçesi ve güncel kayıt gerekir.");
        if(input.EvidenceId is {} proof)await EvidenceAsync(id,proof,ct);
        var units=await db.CampaignShares.Where(x=>x.TenantId==id&&x.OrderId==orderId&&x.ActiveProxyId==proxyId).ToListAsync(ct);
        var change=Guid.NewGuid();foreach(var unit in units){unit.ActiveProxyId=null;unit.Revision=Guid.NewGuid();if(unit.Status==CampaignShareStatus.Eligible)ShareLifecycle.Change(db,unit,CampaignShareStatus.Funded,actor,change,"Document coverage revoked");}
        row.Status=ProxyAuthorizationStatus.Revoked;row.RevokedBy=actor;row.RevokedAtUtc=DateTime.UtcNow;row.RevocationReason=input.Reason.Trim();row.RevocationEvidenceId=input.EvidenceId;row.Revision=Guid.NewGuid();
        await SaveAsync(order,actor,OperationEventKind.ProxyRevoked,"vekâlet kaydı iptal edildi",ct);
    }
}
