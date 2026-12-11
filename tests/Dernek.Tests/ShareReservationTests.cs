using Dernek.Business.Services;
using Dernek.Common.Enums;
using Dernek.Data.Persistence;
using Dernek.Data.Tenancy;
using Dernek.Domain.Entities;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Dernek.Tests;

public sealed class ShareReservationTests
{
    internal static async Task<(Guid First,Guid Second)> RunLifecycleAsync(DernekDbContext db,TenantContext tenant,CurrentUserContext actor,Guid tenantId)
    {
        var creator=new AppUser{TenantId=tenantId,Role=UserRole.TenantAdmin,Code="RES-CREATOR",Email=$"res-{Guid.NewGuid():N}@test.invalid"};
        var reviewer=new AppUser{TenantId=tenantId,Role=UserRole.TenantAdmin,Code="RES-REVIEWER",Email=$"res-{Guid.NewGuid():N}@test.invalid"};
        var proof=new EvidenceDocument{TenantId=tenantId,Code="RES-PROOF",Title="Synthetic capacity record"};
        var donor=new Donor{TenantId=tenantId,Code="RES-DONOR",Name="Reservation test donor"};
        db.AddRange(creator,reviewer,proof,donor);await db.SaveChangesAsync();tenant.Set(tenantId,null,null);actor.Set("Creator",null,creator.Id);
        var operations=new CampaignOperationService(db,tenant,actor);var catalog=new CampaignCatalogService(db,tenant,actor);var finance=new FinanceService(db,tenant,actor);
        var orders=new CampaignOrderService(db,tenant,actor,finance);var proxies=new ProxyAuthorizationService(db,tenant,actor);var service=new ShareReservationService(db,tenant,actor);
        var today=DateTime.UtcNow.Date;
        var operation=await operations.CreateAsync(new(Guid.NewGuid(),null,"Reservation test campaign",CampaignAidKind.Qurbani,today,today.AddDays(30),"TR",null,2000,3));
        var product=await catalog.CreateProductAsync(new(Guid.NewGuid(),operation,"Draft capacity unit",CampaignProductKind.FixedContribution,3));
        var price=await catalog.CreatePriceAsync(new(Guid.NewGuid(),product,CurrencyCode.TRY,100,today,today.AddDays(10)));
        var op=(await operations.ListAsync()).Single(x=>x.Id==operation);
        await finance.SetCampaignPermitAsync(op.CampaignId,false,"",null,null,proof.Id);
        actor.Set("Reviewer",null,reviewer.Id);
        await catalog.PublishPriceAsync(price,(await catalog.ListAsync()).Prices.Single(x=>x.Id==price).Revision);
        await operations.ApproveAsync(operation,new((await operations.ListAsync()).Single(x=>x.Id==operation).Revision,proof.Id));
        actor.Set("Creator",null,creator.Id);
        var input=new OrderInput(Guid.NewGuid(),donor.Id,operation,CurrencyCode.TRY,[new(product,price,3)]);
        var first=await orders.CreateAsync(input);var second=await orders.CreateAsync(input with{CommandId=Guid.NewGuid()});
        foreach(var id in new[]{first,second})await proxies.PrepareUnitsAsync(id,(await proxies.ListAsync(id)).OrderRevision);
        var reservation=new ReserveInput(Guid.NewGuid(),(await service.GetAsync(first)).OrderRevision,30);
        await service.ReserveAsync(first,reservation);
        await service.ReserveAsync(first,reservation);
        var firstData=await service.GetAsync(first);Assert.Equal(3,Assert.Single(firstData.Reservations).Units);
        var units=await service.ListAsync(first);Assert.All(units,x=>Assert.Equal(CampaignShareStatus.Reserved,x.Status));
        Assert.Equal(2,(await service.HistoryAsync(units[0].Id)).Count);
        var secondRevision=(await service.GetAsync(second)).OrderRevision;
        await Assert.ThrowsAsync<InvalidOperationException>(()=>service.ReserveAsync(second,new(Guid.NewGuid(),secondRevision,30)));
        await Assert.ThrowsAsync<InvalidOperationException>(()=>service.ReleaseAsync(first,new(firstData.OrderRevision,"Too early"),true));
        var productRow=(await catalog.ListAsync()).Products.Single(x=>x.Id==product);
        await Assert.ThrowsAsync<InvalidOperationException>(()=>catalog.UpdateProductAsync(product,productRow.Revision,new(Guid.NewGuid(),operation,productRow.Title,productRow.Kind,2)));
        await service.ReleaseAsync(first,new(firstData.OrderRevision,"Released by reviewer"),false);
        Assert.All(await service.ListAsync(first),x=>Assert.Equal(CampaignShareStatus.Draft,x.Status));
        var secondData=await service.GetAsync(second);
        await service.ReserveAsync(second,new(Guid.NewGuid(),secondData.OrderRevision,30));
        // Test-only clock fixture simulates the elapsed TTL without sleeping.
        var expired=await db.CapacityReservations.SingleAsync(x=>x.OrderId==second&&x.Status==CapacityReservationStatus.Active);
        expired.ExpiresAtUtc=DateTime.UtcNow.AddMinutes(-1);await db.SaveChangesAsync();
        secondData=await service.GetAsync(second);Assert.True(Assert.Single(secondData.Reservations).ExpiredByClock);
        await service.ReleaseAsync(second,new(secondData.OrderRevision,"Expired"),true);
        Assert.All(await service.ListAsync(second),x=>Assert.Equal(CampaignShareStatus.Draft,x.Status));
        Assert.Empty(await db.CampaignOrderPayments.Where(x=>x.OrderId==first||x.OrderId==second).ToListAsync());
        return(first,second);
    }

    [Fact]
    public async Task ReservationCapacityReleaseExpiryAndHistory()
    {
        await using var connection=new SqliteConnection("Data Source=:memory:");await connection.OpenAsync();
        var tenant=new TenantContext();var actor=new CurrentUserContext();
        await using var db=new DernekDbContext(new DbContextOptionsBuilder<DernekDbContext>().UseSqlite(connection).Options,tenant);
        await db.Database.EnsureCreatedAsync();var t=new Tenant{Code="RES",Slug="reservation"};db.Add(t);await db.SaveChangesAsync();
        await RunLifecycleAsync(db,tenant,actor,t.Id);
    }
}
