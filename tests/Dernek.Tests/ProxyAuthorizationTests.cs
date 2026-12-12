using Dernek.Business.Services;
using Dernek.Common.Enums;
using Dernek.Data.Persistence;
using Dernek.Data.Tenancy;
using Dernek.Domain.Entities;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Dernek.Tests;

public sealed class ProxyAuthorizationTests
{
    internal static async Task RunLifecycleAsync(DernekDbContext db,TenantContext tenant,CurrentUserContext actor,Guid tenantId)
    {
        var creator=new AppUser{TenantId=tenantId,Role=UserRole.TenantAdmin,Code="PROXY-CREATOR",Email=$"proxy-{Guid.NewGuid():N}@test.invalid"};
        var reviewer=new AppUser{TenantId=tenantId,Role=UserRole.TenantAdmin,Code="PROXY-REVIEWER",Email=$"proxy-{Guid.NewGuid():N}@test.invalid"};
        var donor=new Donor{TenantId=tenantId,Code="PROXY-DONOR",Name="Proxy test donor"};
        var proof=new EvidenceDocument{TenantId=tenantId,Code="PROXY-PROOF",Title="Synthetic authorization record"};
        db.AddRange(creator,reviewer,donor,proof);await db.SaveChangesAsync();tenant.Set(tenantId,null,null);actor.Set("Creator",null,creator.Id);
        var operations=new CampaignOperationService(db,tenant,actor);var catalog=new CampaignCatalogService(db,tenant,actor);
        var finance=new FinanceService(db,tenant,actor);var orders=new CampaignOrderService(db,tenant,actor,finance);
        var proxies=new ProxyAuthorizationService(db,tenant,actor);
        var today=DateTime.UtcNow.Date;
        var operation=await operations.CreateAsync(new(Guid.NewGuid(),null,"Authorization record campaign",CampaignAidKind.Qurbani,today,today.AddDays(30),"TR",null,1000,null));
        var product=await catalog.CreateProductAsync(new(Guid.NewGuid(),operation,"Draft unit",CampaignProductKind.FixedContribution));
        var price=await catalog.CreatePriceAsync(new(Guid.NewGuid(),product,CurrencyCode.TRY,100,today,today.AddDays(10)));
        var op=(await operations.ListAsync()).Single(x=>x.Id==operation);
        await finance.SetCampaignPermitAsync(op.CampaignId,false,"",null,null,proof.Id);
        actor.Set("Reviewer",null,reviewer.Id);
        await catalog.PublishPriceAsync(price,(await catalog.ListAsync()).Prices.Single(x=>x.Id==price).Revision);
        await operations.ApproveAsync(operation,new((await operations.ListAsync()).Single(x=>x.Id==operation).Revision,proof.Id));
        actor.Set("Creator",null,creator.Id);
        var orderInput=new OrderInput(Guid.NewGuid(),donor.Id,operation,CurrencyCode.TRY,[new(product,price,3)]);
        var id=await orders.CreateAsync(orderInput);
        var data=await proxies.ListAsync(id);
        Assert.Equal(3, data.Units.Count);
        await proxies.PrepareUnitsAsync(id,data.OrderRevision);
        await proxies.PrepareUnitsAsync(id,data.OrderRevision);
        data=await proxies.ListAsync(id);Assert.Equal(3,data.Units.Count);Assert.All(data.Units,x=>Assert.False(x.ValidCoverage));
        Assert.Equal(new[]{1,2,3},data.Units.Select(x=>x.UnitNumber));
        var other=await orders.CreateAsync(orderInput with{CommandId=Guid.NewGuid()});
        var otherData=await proxies.ListAsync(other);await proxies.PrepareUnitsAsync(other,otherData.OrderRevision);
        otherData=await proxies.ListAsync(other);
        var input=new ProxyInput(Guid.NewGuid(),data.OrderRevision,data.Units.Take(2).Select(x=>x.Id).ToList(),proof.Id,"Synthetic record reference",ProxyAuthorizationKind.Written,"Recorded document scope",today,today.AddDays(2));
        await Assert.ThrowsAsync<InvalidOperationException>(()=>proxies.CreateAsync(id,input with{ShareIds=[otherData.Units[0].Id]}));
        await Assert.ThrowsAsync<InvalidOperationException>(()=>proxies.CreateAsync(id,input with{EvidenceId=Guid.NewGuid()}));
        var proxy=await proxies.CreateAsync(id,input);
        Assert.Equal(proxy,await proxies.CreateAsync(id,input));
        data=await proxies.ListAsync(id);
        Assert.Equal(2,Assert.Single(data.Proxies).UnitCount);
        Assert.All(data.Units,x=>Assert.False(x.ValidCoverage));
        var reviewInput=new ProxyReviewInput(data.Proxies[0].Revision,proof.Id,true,"Synthetic independent review");
        await Assert.ThrowsAsync<InvalidOperationException>(()=>proxies.ReviewAsync(id,proxy,reviewInput));
        actor.Set("Reviewer",null,reviewer.Id);
        await proxies.ReviewAsync(id,proxy,reviewInput);
        data=await proxies.ListAsync(id);
        Assert.Equal(2,data.Units.Count(x=>x.ValidCoverage));
        Assert.Equal(ProxyAuthorizationStatus.Verified,data.Proxies[0].Status);
        await Assert.ThrowsAsync<InvalidOperationException>(()=>orders.CancelAsync(id,new(data.OrderRevision,"Open document")));
        actor.Set("Creator",null,creator.Id);
        var overlapping=await proxies.CreateAsync(id,input with{CommandId=Guid.NewGuid(),OrderRevision=data.OrderRevision,ShareIds=[data.Units[0].Id]});
        data=await proxies.ListAsync(id);
        actor.Set("Reviewer",null,reviewer.Id);
        await Assert.ThrowsAsync<InvalidOperationException>(()=>proxies.ReviewAsync(id,overlapping,new(data.Proxies.Single(x=>x.Id==overlapping).Revision,proof.Id,true,"Overlapping coverage")));
        await proxies.ReviewAsync(id,overlapping,new(data.Proxies.Single(x=>x.Id==overlapping).Revision,proof.Id,false,"Rejected overlapping document"));
        data=await proxies.ListAsync(id);
        await proxies.RevokeAsync(id,proxy,new(data.Proxies.Single(x=>x.Id==proxy).Revision,"Revoked",proof.Id));
        data=await proxies.ListAsync(id);Assert.All(data.Units,x=>Assert.False(x.ValidCoverage));Assert.All(data.Units,x=>Assert.Null(x.ActiveProxyId));
        actor.Set("Creator",null,creator.Id);
        var expired=await proxies.CreateAsync(id,input with{CommandId=Guid.NewGuid(),OrderRevision=data.OrderRevision,GrantedAtUtc=today.AddDays(-3),ValidUntilUtc=today.AddDays(-1)});
        data=await proxies.ListAsync(id);actor.Set("Reviewer",null,reviewer.Id);
        await Assert.ThrowsAsync<InvalidOperationException>(()=>proxies.ReviewAsync(id,expired,new(data.Proxies.Single(x=>x.Id==expired).Revision,proof.Id,true,"Expired")));
        await proxies.ReviewAsync(id,expired,new(data.Proxies.Single(x=>x.Id==expired).Revision,proof.Id,false,"Expired document"));
        data=await proxies.ListAsync(id);
        actor.Set("Creator",null,creator.Id);
        await Assert.ThrowsAsync<InvalidOperationException>(()=>orders.RecordPaymentAsync(id,new(Guid.NewGuid(),data.OrderRevision,100,CurrencyCode.TRY,DonationChannel.BankTransfer)));
        await orders.CancelAsync(id,new(data.OrderRevision,"Cancelled draft"));
        data=await proxies.ListAsync(id);Assert.Equal(CampaignOrderStatus.Cancelled,data.OrderStatus);
        Assert.Equal(3,data.Units.Count);Assert.All(data.Units,x=>Assert.False(x.ValidCoverage));
        Assert.Empty((await orders.GetAsync(id)).Payments);
        tenant.Clear();await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>proxies.ListAsync(id));tenant.Set(tenantId,null,null);
    }

    [Fact]
    public async Task DocumentCoverageIndependentReviewAndRevocation()
    {
        await using var connection=new SqliteConnection("Data Source=:memory:");await connection.OpenAsync();
        var tenant=new TenantContext();var actor=new CurrentUserContext();
        await using var db=new DernekDbContext(new DbContextOptionsBuilder<DernekDbContext>().UseSqlite(connection).Options,tenant);
        await db.Database.EnsureCreatedAsync();var t=new Tenant{Code="PROXY",Slug="proxy"};db.Add(t);await db.SaveChangesAsync();
        await RunLifecycleAsync(db,tenant,actor,t.Id);
    }
}
