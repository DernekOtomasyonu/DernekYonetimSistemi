using Dernek.Business.Services;
using Dernek.Common.Enums;
using Dernek.Data.Persistence;
using Dernek.Data.Tenancy;
using Dernek.Domain.Entities;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Dernek.Tests;

public sealed class SpeciesRuleFundingTests
{
    internal static async Task RunLifecycleAsync(DernekDbContext db,TenantContext tenant,CurrentUserContext actor,Guid tenantId)
    {
        var creator=new AppUser{TenantId=tenantId,Role=UserRole.TenantAdmin,Code="RULE-CREATOR",Email=$"rule-{Guid.NewGuid():N}@test.invalid"};
        var reviewer=new AppUser{TenantId=tenantId,Role=UserRole.TenantAdmin,Code="RULE-REVIEWER",Email=$"rule-{Guid.NewGuid():N}@test.invalid"};
        var proof=new EvidenceDocument{TenantId=tenantId,Code="RULE-PROOF",Title="Synthetic administrative rule"};
        var donor=new Donor{TenantId=tenantId,Code="RULE-DONOR",Name="Rule test donor"};
        var account=new FinanceAccount{TenantId=tenantId,Code="RULE-ACCOUNT",Bank=new BankDefinition{Name="Test bank RULE",NameKey="TEST-RULE",CountryCode="TR"},Name="Rule test bank",Kind=FinanceAccountKind.Bank,Currency=CurrencyCode.TRY};
        db.AddRange(creator,reviewer,proof,donor,account);await db.SaveChangesAsync();tenant.Set(tenantId,null,null);actor.Set("Creator",null,creator.Id);
        var operations=new CampaignOperationService(db,tenant,actor);var catalog=new CampaignCatalogService(db,tenant,actor);
        var finance=new FinanceService(db,tenant,actor);var orders=new CampaignOrderService(db,tenant,actor,finance);
        var proxies=new ProxyAuthorizationService(db,tenant,actor);var reservations=new ShareReservationService(db,tenant,actor);
        var today=DateTime.UtcNow.Date;
        var ruleInput=new SpeciesRuleInput(Guid.NewGuid(),CampaignSpeciesKind.SmallLivestock,2,proof.Id);
        var rule=await catalog.CreateRuleAsync(ruleInput);
        Assert.Equal(rule,await catalog.CreateRuleAsync(ruleInput));
        var row=(await catalog.ListAsync()).Rules.Single(x=>x.Id==rule);
        await Assert.ThrowsAsync<InvalidOperationException>(()=>catalog.ReviewRuleAsync(rule,new(row.Revision,proof.Id)));
        actor.Set("Reviewer",null,reviewer.Id);await catalog.ReviewRuleAsync(rule,new(row.Revision,proof.Id));
        actor.Set("Creator",null,creator.Id);
        var region = await catalog.CreateRegionAsync(new(Guid.NewGuid(), "TR", "Animal registry region", null, "Europe/Istanbul"));
        var site = await catalog.CreateSiteAsync(new(Guid.NewGuid(), region, null, "Registry site", "Europe/Istanbul"));
        var op=await operations.CreateAsync(new(Guid.NewGuid(),null,"Rule pricing test campaign",CampaignAidKind.Qurbani,today,today.AddDays(20),"TR",null,1000,6,RegionId:region));
        var product=await catalog.CreateProductAsync(new(Guid.NewGuid(),op,"Rule priced product",CampaignProductKind.FixedContribution,6,rule));
        var price=await catalog.CreatePriceAsync(new(Guid.NewGuid(),product,CurrencyCode.TRY,100,today,today.AddDays(10)));
        var operation=(await operations.ListAsync()).Single(x=>x.Id==op);
        await finance.SetCampaignPermitAsync(operation.CampaignId,false,"",null,null,proof.Id);
        actor.Set("Reviewer",null,reviewer.Id);
        var priceRow=(await catalog.ListAsync()).Prices.Single(x=>x.Id==price);
        await Assert.ThrowsAsync<InvalidOperationException>(()=>catalog.PublishPriceAsync(price,priceRow.Revision));
        await catalog.PublishPriceAsync(price,priceRow.Revision,evidenceId:proof.Id);
        await operations.ApproveAsync(op,new((await operations.ListAsync()).Single(x=>x.Id==op).Revision,proof.Id));
        var animals = new CampaignAnimalService(db, tenant, actor);
        var animal = new CampaignAnimalInput(Guid.NewGuid(), op, product, rule, site, proof.Id, " test-1 ");
        Assert.Equal(animal.CommandId, await animals.CreateAsync(animal));
        Assert.Equal(animal.CommandId, await animals.CreateAsync(animal));
        Assert.Equal("TEST-1", Assert.Single(await animals.ListAsync(op)).Tag);
        await Assert.ThrowsAsync<InvalidOperationException>(() => animals.CreateAsync(animal with { Tag = "test-2" }));
        await Assert.ThrowsAsync<KeyNotFoundException>(() => animals.CreateAsync(animal with { CommandId = Guid.NewGuid(), SiteId = Guid.NewGuid() }));
        var quote=await catalog.QuoteAsync(product,CurrencyCode.TRY,2);Assert.Equal(200m,quote.TotalAmount);
        var ruleRevision=(await catalog.ListAsync()).Rules.Single(x=>x.Id==rule).Revision;
        await Assert.ThrowsAsync<InvalidOperationException>(()=>catalog.RetireRuleAsync(rule,ruleRevision));
        actor.Set("Creator",null,creator.Id);
        var input=new OrderInput(Guid.NewGuid(),donor.Id,op,CurrencyCode.TRY,[new(product,price,2)]);
        var id=await orders.CreateAsync(input);
        var line=await db.CampaignOrderLines.AsNoTracking().SingleAsync(x=>x.OrderId==id);
        Assert.Equal(rule,line.SpeciesRuleId);Assert.Equal(2,line.RuleCapacitySnapshot);
        var initialRevision=(await orders.GetAsync(id)).Order.Revision;
        await Assert.ThrowsAsync<InvalidOperationException>(()=>orders.RecordPaymentAsync(id,new(Guid.NewGuid(),initialRevision,100,CurrencyCode.TRY,DonationChannel.BankTransfer)));
        await proxies.PrepareUnitsAsync(id,(await proxies.ListAsync(id)).OrderRevision);
        await reservations.ReserveAsync(id,new(Guid.NewGuid(),(await reservations.GetAsync(id)).OrderRevision,30));
        var data=await proxies.ListAsync(id);
        var proxy=await proxies.CreateAsync(id,new(Guid.NewGuid(),data.OrderRevision,[data.Units[0].Id],proof.Id,"Synthetic reference",ProxyAuthorizationKind.Written,"Documented scope",today,today.AddDays(5)));
        actor.Set("Reviewer",null,reviewer.Id);data=await proxies.ListAsync(id);
        await proxies.ReviewAsync(id,proxy,new(data.Proxies.Single().Revision,proof.Id,true,"Independent review"));
        actor.Set("Creator",null,creator.Id);
        var p1=await orders.RecordPaymentAsync(id,new(Guid.NewGuid(),(await orders.GetAsync(id)).Order.Revision,100,CurrencyCode.TRY,DonationChannel.BankTransfer));
        var p2=await orders.RecordPaymentAsync(id,new(Guid.NewGuid(),(await orders.GetAsync(id)).Order.Revision,100,CurrencyCode.TRY,DonationChannel.BankTransfer));
        actor.Set("Reviewer",null,reviewer.Id);
        await orders.ConfirmPaymentAsync(id,p1,new(account.Id,"RULE-PAY-1",proof.Id,"TR",today));
        Assert.All(await reservations.ListAsync(id),x=>Assert.Equal(CampaignShareStatus.Reserved,x.Status));
        await orders.ConfirmPaymentAsync(id,p2,new(account.Id,"RULE-PAY-2",proof.Id,"TR",today));
        var shares=await reservations.ListAsync(id);
        Assert.Equal(1,shares.Count(x=>x.Status==CampaignShareStatus.Eligible));
        Assert.Equal(1,shares.Count(x=>x.Status==CampaignShareStatus.Funded));
        Assert.Equal(CapacityReservationStatus.Converted,(await reservations.GetAsync(id)).Reservations.Single().Status);
        data=await proxies.ListAsync(id);
        await proxies.RevokeAsync(id,proxy,new(data.Proxies.Single().Revision,"Revoked",proof.Id));
        Assert.All(await reservations.ListAsync(id),x=>Assert.Equal(CampaignShareStatus.Funded,x.Status));
        // Late payment is posted as evidence, never allocates expired capacity.
        actor.Set("Creator",null,creator.Id);
        var late=await orders.CreateAsync(input with{CommandId=Guid.NewGuid()});
        await proxies.PrepareUnitsAsync(late,(await proxies.ListAsync(late)).OrderRevision);
        await reservations.ReserveAsync(late,new(Guid.NewGuid(),(await reservations.GetAsync(late)).OrderRevision,30));
        var pending=await orders.RecordPaymentAsync(late,new(Guid.NewGuid(),(await orders.GetAsync(late)).Order.Revision,200,CurrencyCode.TRY,DonationChannel.BankTransfer));
        var held=await db.CapacityReservations.SingleAsync(x=>x.OrderId==late);
        held.ExpiresAtUtc=DateTime.UtcNow.AddMinutes(-1);await db.SaveChangesAsync();
        actor.Set("Reviewer",null,reviewer.Id);
        await orders.ConfirmPaymentAsync(late,pending,new(account.Id,"RULE-LATE-PAY",proof.Id,"TR",today));
        var lateOrder=(await orders.GetAsync(late)).Order;
        Assert.Equal(200m,lateOrder.Confirmed);Assert.Equal(ShareFundingIssue.ReservationExpired,lateOrder.FundingIssue);
        Assert.All(await reservations.ListAsync(late),x=>Assert.Equal(CampaignShareStatus.FundingIssue,x.Status));
        actor.Set("Creator",null,creator.Id);
        var refund=await orders.RequestRefundAsync(id,new(Guid.NewGuid(),(await orders.GetAsync(id)).Order.Revision,p1,100,"Synthetic refund",proof.Id));
        actor.Set("Reviewer",null,reviewer.Id);
        await orders.ConfirmRefundAsync(id,refund,new(account.Id,"RULE-REFUND",proof.Id,today));
        Assert.All(await reservations.ListAsync(id),x=>Assert.Equal(CampaignShareStatus.FundingIssue,x.Status));
        Assert.Equal(CapacityReservationStatus.Released,(await reservations.GetAsync(id)).Reservations.Single().Status);
    }
    [Fact]
    public async Task ApprovedSnapshotAndReservationGateAdministrativeFunding()
    {
        await using var connection=new SqliteConnection("Data Source=:memory:");await connection.OpenAsync();
        var tenant=new TenantContext();var actor=new CurrentUserContext();
        await using var db=new DernekDbContext(new DbContextOptionsBuilder<DernekDbContext>().UseSqlite(connection).Options,tenant);
        await db.Database.EnsureCreatedAsync();var t=new Tenant{Code="RULE",Slug="rule"};db.Add(t);await db.SaveChangesAsync();
        await RunLifecycleAsync(db,tenant,actor,t.Id);
    }
}
