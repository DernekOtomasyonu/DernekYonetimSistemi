using Dernek.Common.Enums;
using Dernek.Data.Persistence;
using Dernek.Data.Tenancy;
using Dernek.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Dernek.Business.Services;

public sealed record ReserveInput(Guid CommandId,Guid Revision,int TtlMinutes);
public sealed record ReservationReleaseInput(Guid Revision,string Reason);
public sealed record ReservationRow(Guid Id,string Product,int Units,DateTime ExpiresAtUtc,CapacityReservationStatus Status,bool ExpiredByClock);
public sealed record ShareReservationData(Guid OrderRevision,CampaignOrderStatus OrderStatus,int? CampaignCapacity,List<ReservationRow> Reservations);
public sealed record ShareRegistryRow(Guid Id,string Code,Guid OrderId,string OrderCode,string Product,int UnitNumber,CampaignShareStatus Status,bool ValidProxy,DateTime? ReservationExpiresUtc,bool ExpiredByClock);
public sealed record ShareHistoryRow(Guid Id,DateTime OccurredAtUtc,CampaignShareStatus? PreviousStatus,CampaignShareStatus NewStatus,string Reason);
public sealed record LegacyReviewSummary(int HistoricalRecords,int RecordsWithDonationIdentity,int UnresolvedRecords);

public sealed class ShareReservationService(DernekDbContext db,ITenantContext tenant,ICurrentUserContext user)
{
    private async Task<(Guid Tenant,Guid Actor)> ScopeAsync(CancellationToken ct)
    {
        var id=tenant.TenantId??throw new UnauthorizedAccessException();var actor=user.UserId??throw new UnauthorizedAccessException();
        await PermissionPolicy.EnsureAsync(db,id,actor,PermissionArea.Finance,ct);
        if(!await db.Tenants.AnyAsync(x=>x.Id==id&&x.Status==TenantStatus.Active,ct))throw new UnauthorizedAccessException();
        return(id,actor);
    }
    private async Task<CampaignOrder> OrderAsync(Guid id,Guid orderId,CancellationToken ct,bool tracking=true)
    {
        var query=tracking?db.CampaignOrders.AsQueryable():db.CampaignOrders.AsNoTracking();
        var order=await query.Include(x=>x.Operation).SingleOrDefaultAsync(x=>x.TenantId==id&&x.Id==orderId,ct)??throw new KeyNotFoundException();
        if(order.Operation.AidKind!=CampaignAidKind.Qurbani)throw new InvalidOperationException("Bu sipariş birim rezervasyonu kullanmaz.");
        return order;
    }
    private IQueryable<CapacityReservation> ByOrder(Guid id,Guid order)=>db.CapacityReservations.Where(x=>x.TenantId==id&&x.OrderId==order);
    private async Task SaveAsync(CampaignOrder order,Guid actor,OperationEventKind kind,string action,CancellationToken ct)
    {
        order.Revision=Guid.NewGuid();order.Operation.Revision=Guid.NewGuid();
        OperationOutbox.Append(db,order.TenantId,actor,order.Id,order.Revision,kind);
        AuditHelper.Append(db,tenant,user,$"{order.Id} {action}","Hisse Sicili");
        try{await db.SaveChangesAsync(ct);}catch(DbUpdateException){db.ChangeTracker.Clear();throw;}
    }
    public async Task<ShareReservationData> GetAsync(Guid orderId,CancellationToken ct=default)
    {
        var(id,_)=await ScopeAsync(ct);var order=await OrderAsync(id,orderId,ct,false);var now=DateTime.UtcNow;
        var rows=await ByOrder(id,orderId).AsNoTracking().OrderByDescending(x=>x.CreatedAtUtc)
            .Select(x=>new ReservationRow(x.Id,x.OrderLine.ProductTitle,x.Units,x.ExpiresAtUtc,x.Status,x.Status==CapacityReservationStatus.Active&&x.ExpiresAtUtc<=now)).ToListAsync(ct);
        return new(order.Revision,order.Status,order.Operation.CapacityUnits,rows);
    }
    public async Task ReserveAsync(Guid orderId,ReserveInput input,CancellationToken ct=default)
    {
        var(id,actor)=await ScopeAsync(ct);var order=await OrderAsync(id,orderId,ct);
        if(input.CommandId==Guid.Empty||input.TtlMinutes is <5 or >1440)throw new InvalidOperationException("Rezervasyon süresi 5–1440 dakika arasında olmalıdır.");
        var prior=await db.CapacityReservations.AsNoTracking().Where(x=>x.TenantId==id&&x.CommandId==input.CommandId).ToListAsync(ct);
        if(prior.Count>0){if(prior.Any(x=>x.OrderId!=orderId||x.CreatedBy!=actor||x.RequestedTtlMinutes!=input.TtlMinutes))throw new InvalidOperationException("İşlem referansı kullanılmış.");return;}
        var now=DateTime.UtcNow;
        if(order.Revision!=input.Revision||order.Status!=CampaignOrderStatus.Open||order.Operation.Status!=CampaignOperationStatus.Active||
            order.Operation.StartUtc>now||order.Operation.EndUtc<=now||order.Operation.CapacityUnits is null or <=0)
            throw new InvalidOperationException("Güncel açık sipariş ve tanımlı kampanya kapasitesi gereklidir.");
        if(await db.CampaignOrderPayments.AnyAsync(x=>x.TenantId==id&&x.OrderId==orderId&&x.Donation.Status!=DonationStatus.Cancelled,ct))
            throw new InvalidOperationException("Ödeme hareketi olan siparişin rezervasyonu bu ekrandan değiştirilemez.");
        var lines=await db.CampaignOrderLines.Include(x=>x.Product).Include(x=>x.Price).Where(x=>x.TenantId==id&&x.OrderId==orderId).ToListAsync(ct);
        var units=await db.CampaignShares.Where(x=>x.TenantId==id&&x.OrderId==orderId).ToListAsync(ct);
        if(lines.Count==0||lines.Any(x=>!x.Product.Enabled||x.Price.Status!=CampaignPriceStatus.Published||x.Price.EndUtc<=now)||
            units.Count!=lines.Sum(x=>x.Quantity)||lines.Any(l=>units.Count(u=>u.OrderLineId==l.Id)!=l.Quantity))
            throw new InvalidOperationException("Yayınlı ürün/fiyat ve tüm taslak birim kimlikleri gereklidir.");
        var old=await ByOrder(id,orderId).Where(x=>x.Status==CapacityReservationStatus.Active||x.Status==CapacityReservationStatus.Converted).ToListAsync(ct);
        if(old.Any(x=>x.Status==CapacityReservationStatus.Converted||x.ExpiresAtUtc>now))
            throw new InvalidOperationException("Siparişin etkin rezervasyonu zaten mevcut.");
        var held=await db.CapacityReservations.Where(x=>x.TenantId==id&&x.OperationId==order.OperationId&&(x.Status==CapacityReservationStatus.Converted||x.Status==CapacityReservationStatus.Active&&x.ExpiresAtUtc>now))
            .Select(x=>x.Units).ToListAsync(ct);
        if(held.Sum(x=>(long)x)+units.Count>order.Operation.CapacityUnits.Value)throw new InvalidOperationException("Kampanya kapasitesi yetersiz.");
        foreach(var line in lines.Where(l=>l.Product.CapacityUnits.HasValue))
        {
            var used=await db.CapacityReservations.Where(x=>x.TenantId==id&&x.ProductId==line.ProductId&&(x.Status==CapacityReservationStatus.Converted||x.Status==CapacityReservationStatus.Active&&x.ExpiresAtUtc>now))
                .Select(x=>x.Units).ToListAsync(ct);
            if(used.Sum(x=>(long)x)+line.Quantity>line.Product.CapacityUnits!.Value)throw new InvalidOperationException("Ürün kapasitesi yetersiz.");
        }
        var until=new[]{now.AddMinutes(input.TtlMinutes),order.Operation.EndUtc,lines.Min(x=>x.Price.EndUtc)}.Min();
        if(until<=now)throw new InvalidOperationException("Rezervasyon süresi geçersiz.");
        foreach(var previous in old){previous.Status=CapacityReservationStatus.Expired;previous.ReleasedAtUtc=now;previous.ReleaseReason="Expired";previous.Revision=Guid.NewGuid();}
        // Save expiry first within a single transaction to release the partial unique active slot.
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        try
        {
            if(old.Count>0)
            {
                var expiry=Guid.NewGuid();foreach(var unit in units)ShareLifecycle.Change(db,unit,CampaignShareStatus.Draft,actor,expiry,"Reservation expired");
                await db.SaveChangesAsync(ct);
            }
            var firstLine=true;
            foreach(var line in lines)
            {
                db.CapacityReservations.Add(new(){Id=firstLine?input.CommandId:Guid.NewGuid(),TenantId=id,Code=$"RES-{Guid.NewGuid():N}",OrderId=orderId,OrderLineId=line.Id,OperationId=order.OperationId,ProductId=line.ProductId,
                    CommandId=input.CommandId,RequestedTtlMinutes=input.TtlMinutes,Units=line.Quantity,ExpiresAtUtc=until,CreatedBy=actor,Status=CapacityReservationStatus.Active});
                firstLine=false;line.Product.Revision=Guid.NewGuid();
            }
            foreach(var unit in units)ShareLifecycle.Change(db,unit,CampaignShareStatus.Reserved,actor,input.CommandId,"Capacity reserved");
            await SaveAsync(order,actor,OperationEventKind.ShareReserved,"kapasite rezervasyonu kaydedildi",ct);
            await tx.CommitAsync(ct);
        }
        catch{db.ChangeTracker.Clear();throw;}
    }
    public async Task ReleaseAsync(Guid orderId,ReservationReleaseInput input,bool expire,CancellationToken ct=default)
    {
        var(id,actor)=await ScopeAsync(ct);var order=await OrderAsync(id,orderId,ct);
        if(order.Revision!=input.Revision||order.Status!=CampaignOrderStatus.Open||string.IsNullOrWhiteSpace(input.Reason)||input.Reason.Length>500)
            throw new InvalidOperationException("Güncel rezervasyon ve gerekçe gerekir.");
        if(await db.CampaignOrderPayments.AnyAsync(x=>x.TenantId==id&&x.OrderId==orderId&&x.Donation.Status!=DonationStatus.Cancelled,ct))
            throw new InvalidOperationException("Ödeme hareketi bulunan rezervasyon finans incelemesi gerektirir.");
        var active=await ByOrder(id,orderId).Include(x=>x.Product).Where(x=>x.Status==CapacityReservationStatus.Active).ToListAsync(ct);
        if(active.Count==0)return;
        var now=DateTime.UtcNow;
        if(expire&&active.Any(x=>x.ExpiresAtUtc>now))throw new InvalidOperationException("Rezervasyon süresi henüz dolmadı.");
        foreach(var row in active){row.Status=expire?CapacityReservationStatus.Expired:CapacityReservationStatus.Released;row.ReleasedAtUtc=now;row.ReleaseReason=input.Reason.Trim();row.Revision=Guid.NewGuid();row.Product.Revision=Guid.NewGuid();}
        var change=Guid.NewGuid();var units=await db.CampaignShares.Where(x=>x.TenantId==id&&x.OrderId==orderId).ToListAsync(ct);
        foreach(var unit in units)ShareLifecycle.Change(db,unit,CampaignShareStatus.Draft,actor,change,expire?"Reservation expired":"Reservation released");
        await SaveAsync(order,actor,expire?OperationEventKind.ShareReservationExpired:OperationEventKind.ShareReservationReleased,"rezervasyon sona erdi",ct);
    }
    public async Task<List<ShareRegistryRow>> ListAsync(Guid? orderId,int offset=0,int limit=100,CancellationToken ct=default)
    {
        var(id,_)=await ScopeAsync(ct);if(offset<0||limit is <1 or >500)throw new InvalidOperationException("Geçerli sayfalama gerekir.");
        var now=DateTime.UtcNow;
        var query=db.CampaignShares.AsNoTracking().Where(x=>x.TenantId==id);
        if(orderId.HasValue)query=query.Where(x=>x.OrderId==orderId);
        return await query.OrderBy(x=>x.OrderId).ThenBy(x=>x.OrderLineId).ThenBy(x=>x.UnitNumber).Skip(offset).Take(limit)
            .Select(x=>new ShareRegistryRow(x.Id,x.Code,x.OrderId,x.Order.Code,x.OrderLine.ProductTitle,x.UnitNumber,x.Status==CampaignShareStatus.Eligible&&(x.ActiveProxy==null||x.ActiveProxy.Status!=ProxyAuthorizationStatus.Verified||x.ActiveProxy.ValidUntilUtc!=null&&x.ActiveProxy.ValidUntilUtc<=now)?CampaignShareStatus.Funded:x.Status,
                x.ActiveProxy!=null&&x.ActiveProxy.Status==ProxyAuthorizationStatus.Verified&&(x.ActiveProxy.ValidUntilUtc==null||x.ActiveProxy.ValidUntilUtc>now),
                db.CapacityReservations.Where(r=>r.TenantId==id&&r.OrderLineId==x.OrderLineId&&r.Status==CapacityReservationStatus.Active).Select(r=>(DateTime?)r.ExpiresAtUtc).SingleOrDefault(),
                db.CapacityReservations.Any(r=>r.TenantId==id&&r.OrderLineId==x.OrderLineId&&r.Status==CapacityReservationStatus.Active&&r.ExpiresAtUtc<=now))).ToListAsync(ct);
    }
    public async Task<List<ShareHistoryRow>> HistoryAsync(Guid shareId,CancellationToken ct=default)
    {
        var(id,_)=await ScopeAsync(ct);if(!await db.CampaignShares.AnyAsync(x=>x.TenantId==id&&x.Id==shareId,ct))throw new KeyNotFoundException();
        return await db.CampaignShareEvents.AsNoTracking().Where(x=>x.TenantId==id&&x.ShareId==shareId).OrderBy(x=>x.CreatedAtUtc)
            .Select(x=>new ShareHistoryRow(x.Id,x.CreatedAtUtc,x.PreviousStatus,x.NewStatus,x.Reason)).ToListAsync(ct);
    }
    public async Task<LegacyReviewSummary> LegacyAsync(CancellationToken ct=default)
    {
        var(id,_)=await ScopeAsync(ct);
        var count=await db.QurbaniRecords.CountAsync(x=>x.TenantId==id,ct);
        var known=await db.QurbaniRecords.CountAsync(x=>x.TenantId==id&&db.Donations.Any(d=>d.TenantId==id&&d.QurbaniRecordId==x.Id&&d.DonorId.HasValue),ct);
        // No automatic linkage: even an existing ERP identity is not proof of a matching new share.
        return new(count,known,count);
    }
}
