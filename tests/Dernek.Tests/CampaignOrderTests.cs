using Dernek.Business.Services;
using Dernek.Common.Enums;
using Dernek.Data.Persistence;
using Dernek.Data.Tenancy;
using Dernek.Domain.Entities;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Dernek.Tests;

public sealed class CampaignOrderTests
{
    internal static async Task RunLifecycleAsync(DernekDbContext db,TenantContext tenant,CurrentUserContext actor, Guid tenantId)
    {
        var creator=new AppUser{TenantId=tenantId,Code="ORDER-ADMIN",Email=$"order-{Guid.NewGuid():N}@test.invalid",Role=UserRole.TenantAdmin};
        var reviewer=new AppUser{TenantId=tenantId,Code="REVIEWER",Email=$"review-{Guid.NewGuid():N}@test.invalid",Role=UserRole.TenantAdmin};
        var proof=new EvidenceDocument{TenantId=tenantId,Code="ORDER-PROOF",Title="Synthetic proof"};
        var donor=new Donor{TenantId=tenantId,Code="ORDER-DONOR",Name="Order donor"};
        var account=new FinanceAccount{TenantId=tenantId,Code="ORDER-ACCOUNT",Bank=new BankDefinition{Name="Test bank ORDER",NameKey="TEST-ORDER",CountryCode="TR"},Name="Test bank",Kind=FinanceAccountKind.Bank,Currency=CurrencyCode.TRY};
        db.AddRange(creator,reviewer,proof,donor,account);await db.SaveChangesAsync();
        tenant.Set(tenantId,null,null);actor.Set("Creator",null,creator.Id);
        var operations=new CampaignOperationService(db,tenant,actor);
        var catalog=new CampaignCatalogService(db,tenant,actor);
        var finance=new FinanceService(db,tenant,actor);
        var service=new CampaignOrderService(db,tenant,actor,finance);
        var today=DateTime.UtcNow.Date;
        var opId=await operations.CreateAsync(new(Guid.NewGuid(),null,"Order campaign",CampaignAidKind.Other,today,today.AddDays(20),"TR",null,2000,null));
        var product=await catalog.CreateProductAsync(new(Guid.NewGuid(),opId,"Fixed aid",CampaignProductKind.FixedContribution));
        var price=await catalog.CreatePriceAsync(new(Guid.NewGuid(),product,CurrencyCode.TRY,500,today,today.AddDays(10)));
        var orderInput=new OrderInput(Guid.NewGuid(),donor.Id,opId,CurrencyCode.TRY,[new(product,price,2)]);
        await Assert.ThrowsAsync<InvalidOperationException>(()=>service.CreateAsync(orderInput));
        var op=(await operations.ListAsync()).Single(x=>x.Id==opId);
        await finance.SetCampaignPermitAsync(op.CampaignId,false,"",null,null,proof.Id);
        actor.Set("Reviewer",null,reviewer.Id);
        await catalog.PublishPriceAsync(price,(await catalog.ListAsync()).Prices.Single(x=>x.Id==price).Revision);
        await operations.ApproveAsync(opId,new((await operations.ListAsync()).Single(x=>x.Id==opId).Revision,proof.Id));
        actor.Set("Creator",null,creator.Id);
        var id=await service.CreateAsync(orderInput);
        Assert.Equal(id,await service.CreateAsync(orderInput));
        var detail=await service.GetAsync(id);
        Assert.Equal(1000m,detail.Order.TotalAmount);
        Assert.Empty(detail.Payments);Assert.Equal(0m,detail.Order.Confirmed);
        Assert.Equal(500m,Assert.Single(detail.Lines).UnitAmount);
        await Assert.ThrowsAsync<InvalidOperationException>(()=>service.RecordPaymentAsync(id,new(Guid.NewGuid(),detail.Order.Revision,1001,CurrencyCode.TRY,DonationChannel.BankTransfer)));
        await Assert.ThrowsAsync<InvalidOperationException>(()=>service.RecordPaymentAsync(id,new(Guid.NewGuid(),detail.Order.Revision,500,CurrencyCode.USD,DonationChannel.BankTransfer)));
        var firstInput=new OrderPaymentInput(Guid.NewGuid(),detail.Order.Revision,400,CurrencyCode.TRY,DonationChannel.BankTransfer);
        var payment1=await service.RecordPaymentAsync(id,firstInput);
        Assert.Equal(payment1,await service.RecordPaymentAsync(id,firstInput));
        detail=await service.GetAsync(id);Assert.Equal(400m,detail.Order.Pending);Assert.Equal(0m,detail.Order.Confirmed);
        var payment2=await service.RecordPaymentAsync(id,new(Guid.NewGuid(),detail.Order.Revision,600,CurrencyCode.TRY,DonationChannel.BankTransfer));
        var review1=new OrderPaymentReview(account.Id,"ORDER-REF-1",proof.Id,"TR",today);
        await Assert.ThrowsAsync<InvalidOperationException>(()=>service.ConfirmPaymentAsync(id,payment1,review1));
        actor.Set("Reviewer",null,reviewer.Id);
        await service.ConfirmPaymentAsync(id,payment1,review1);
        await service.ConfirmPaymentAsync(id,payment1,review1);
        detail=await service.GetAsync(id);Assert.Equal(400m,detail.Order.Confirmed);Assert.Equal(CampaignOrderStatus.Open,detail.Order.Status);
        await Assert.ThrowsAsync<InvalidOperationException>(()=>service.ConfirmPaymentAsync(id,payment2,review1));
        var review2=review1 with{Reference="ORDER-REF-2"};
        await service.ConfirmPaymentAsync(id,payment2,review2);
        detail=await service.GetAsync(id);Assert.Equal(1000m,detail.Order.Confirmed);Assert.Equal(CampaignOrderStatus.Settled,detail.Order.Status);
        Assert.Equal(0m,detail.Order.Pending);
        var paymentIds=detail.Payments.Select(x=>x.DonationId).ToList();
        Assert.Equal(2,await db.Donations.CountAsync(x=>paymentIds.Contains(x.Id)));
        var originalCashIds=await db.CashflowEntries.Where(x=>x.DonationId.HasValue&&paymentIds.Contains(x.DonationId.Value)).Select(x=>x.Id).ToListAsync();
        Assert.Equal(2,originalCashIds.Count);
        Assert.Equal(4,await db.LedgerEntries.CountAsync(x=>x.CashflowEntryId.HasValue&&originalCashIds.Contains(x.CashflowEntryId.Value)));
        actor.Set("Creator",null,creator.Id);
        await Assert.ThrowsAsync<InvalidOperationException>(()=>service.CancelAsync(id,new(detail.Order.Revision,"Cannot cancel paid")));
        await Assert.ThrowsAsync<InvalidOperationException>(()=>service.RequestRefundAsync(id,new(Guid.NewGuid(),detail.Order.Revision,payment1,401,"Too much",proof.Id)));
        var mistaken=await service.RequestRefundAsync(id,new(Guid.NewGuid(),detail.Order.Revision,payment1,50,"Mistaken request",proof.Id));
        detail=await service.GetAsync(id);
        await service.CancelRefundAsync(id,mistaken,new(detail.Order.Revision,"Correction"));
        detail=await service.GetAsync(id);
        Assert.Equal(OrderRefundStatus.Cancelled,Assert.Single(detail.Refunds).Status);
        Assert.Equal(0m,detail.Order.RefundPending);
        Assert.Equal(1000m,detail.Order.Confirmed);
        var refund=await service.RequestRefundAsync(id,new(Guid.NewGuid(),detail.Order.Revision,payment1,100,"Test documented correction",proof.Id));
        detail=await service.GetAsync(id);Assert.Equal(1000m,detail.Order.Confirmed);Assert.Equal(100m,detail.Order.RefundPending);
        var refundReview=new OrderRefundReview(account.Id,"ORDER-REFUND-1",proof.Id,today);
        await Assert.ThrowsAsync<InvalidOperationException>(()=>service.ConfirmRefundAsync(id,refund,refundReview));
        actor.Set("Reviewer",null,reviewer.Id);
        var originalId = detail.Payments.Single(p => p.Id == payment1).DonationId;
        var source = db.CashflowEntries.Where(c => c.TenantId == tenantId && c.DonationId == originalId);
        await source.ExecuteUpdateAsync(s => s.SetProperty(c => c.Amount, 399m));
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.ConfirmRefundAsync(id, refund, refundReview));
        Assert.Equal(1000m, (await service.GetAsync(id)).Order.Confirmed);
        await source.ExecuteUpdateAsync(s => s.SetProperty(c => c.Amount, 400m));
        await service.ConfirmRefundAsync(id,refund,refundReview);
        await service.ConfirmRefundAsync(id,refund,refundReview);
        detail=await service.GetAsync(id);Assert.Equal(900m,detail.Order.Confirmed);Assert.Equal(CampaignOrderStatus.Open,detail.Order.Status);
        Assert.Equal(900m,(await db.Donors.AsNoTracking().SingleAsync(x=>x.Id==donor.Id)).TotalDonatedTry);
        Assert.Equal(900m,(await db.Campaigns.AsNoTracking().SingleAsync(x=>x.Id==op.CampaignId)).RaisedTry);
        var refundCash=Assert.Single(detail.Refunds,x=>x.Status==OrderRefundStatus.Confirmed).CashflowId;
        var reversal=await db.LedgerEntries.AsNoTracking().Where(x=>x.CashflowEntryId==refundCash).ToListAsync();
        Assert.Equal(100m,reversal.Sum(x=>x.DebitTry));Assert.Equal(100m,reversal.Sum(x=>x.CreditTry));
        Assert.Equal(2,await db.Donations.CountAsync(x=>paymentIds.Contains(x.Id)&&x.Status==DonationStatus.Approved));
        var uncollected=await service.CreateAsync(orderInput with{CommandId=Guid.NewGuid()});
        var open=await service.GetAsync(uncollected);
        var pending=await service.RecordPaymentAsync(uncollected,new(Guid.NewGuid(),open.Order.Revision,50,CurrencyCode.TRY,DonationChannel.BankTransfer));
        open=await service.GetAsync(uncollected);
        var pendingId = Assert.Single(open.Payments).DonationId;
        var movement = db.CashflowEntries.Where(c => c.TenantId == tenantId && c.DonationId == pendingId);
        await movement.ExecuteUpdateAsync(s => s.SetProperty(c => c.Amount, 49m));
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.CancelAsync(uncollected, new(open.Order.Revision, "Cancellation")));
        Assert.Equal(DonationStatus.PendingReconciliation, Assert.Single((await service.GetAsync(uncollected)).Payments).Status);
        await movement.ExecuteUpdateAsync(s => s.SetProperty(c => c.Amount, 50m));
        await service.CancelAsync(uncollected,new(open.Order.Revision,"Cancellation"));
        open=await service.GetAsync(uncollected);Assert.Equal(CampaignOrderStatus.Cancelled,open.Order.Status);Assert.Equal(DonationStatus.Cancelled,Assert.Single(open.Payments).Status);
        actor.Set("Creator",null,creator.Id);
        await Assert.ThrowsAsync<InvalidOperationException>(()=>service.ConfirmPaymentAsync(uncollected,pending,review1 with{Reference="CANCELLED"}));
        tenant.Clear();await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.ListAsync());
        tenant.Set(tenantId,null,null);
    }

    internal static async Task RunFxLifecycleAsync(DernekDbContext db,TenantContext tenant,CurrentUserContext actor,Guid tenantId)
    {
        var creator=new AppUser{TenantId=tenantId,Code="FX-CREATOR",Role=UserRole.TenantAdmin,Email=$"fx-{Guid.NewGuid():N}@test.invalid"};
        var reviewer=new AppUser{TenantId=tenantId,Code="FX-REVIEWER",Role=UserRole.TenantAdmin,Email=$"fx-{Guid.NewGuid():N}@test.invalid"};
        var proof=new EvidenceDocument{TenantId=tenantId,Code="FX-PROOF",Title="Synthetic proof"};
        var member = new Member { TenantId = tenantId, Code = "FX-MEMBER", FullName = "FX donor" };
        var login = new AppUser { TenantId = tenantId, MemberId = member.Id, Code = "FX-LOGIN", Role = UserRole.Member, Email = "fx-member@test.invalid" };
        var donor = new Donor { TenantId = tenantId, Code = "FX-DONOR", Name = "FX donor", MemberId = member.Id };
        db.AddRange(member, login);
        var owner = new CurrentUserContext();
        owner.Set("Member", null, login.Id);
        var portal = new MemberPortalService(db, tenant, owner);
        var account=new FinanceAccount{TenantId=tenantId,Code="FX-ACCOUNT",Bank=new BankDefinition{Name="Test bank FX",NameKey="TEST-FX",CountryCode="TR"},Name="USD bank",Kind=FinanceAccountKind.Bank,Currency=CurrencyCode.USD};
        db.AddRange(creator,reviewer,proof,donor,account);await db.SaveChangesAsync();
        tenant.Set(tenantId,null,null);actor.Set("Creator",null,creator.Id);
        var operations=new CampaignOperationService(db,tenant,actor);var catalog=new CampaignCatalogService(db,tenant,actor);
        var finance=new FinanceService(db,tenant,actor);var service=new CampaignOrderService(db,tenant,actor,finance);
        var today=DateTime.UtcNow.Date;
        var opId=await operations.CreateAsync(new(Guid.NewGuid(),null,"Currency campaign",CampaignAidKind.Other,today,today.AddDays(10),"TR",null,5000,null));
        var product=await catalog.CreateProductAsync(new(Guid.NewGuid(),opId,"Currency product",CampaignProductKind.FixedContribution));
        var price=await catalog.CreatePriceAsync(new(Guid.NewGuid(),product,CurrencyCode.USD,100,today,today.AddDays(5)));
        var op=(await operations.ListAsync()).Single(x=>x.Id==opId);
        await finance.SetCampaignPermitAsync(op.CampaignId,false,"",null,null,proof.Id);
        actor.Set("Reviewer",null,reviewer.Id);
        await catalog.PublishPriceAsync(price,(await catalog.ListAsync()).Prices.Single(x=>x.Id==price).Revision);
        await operations.ApproveAsync(opId,new((await operations.ListAsync()).Single(x=>x.Id==opId).Revision,proof.Id));
        actor.Set("Creator",null,creator.Id);
        var id=await service.CreateAsync(new(Guid.NewGuid(),donor.Id,opId,CurrencyCode.USD,[new(product,price,1)]));
        var order=(await service.GetAsync(id)).Order;
        var payment=await service.RecordPaymentAsync(id,new(Guid.NewGuid(),order.Revision,100,CurrencyCode.USD,DonationChannel.BankTransfer));
        actor.Set("Reviewer",null,reviewer.Id);
        await service.ConfirmPaymentAsync(id,payment,new(account.Id,"FX-PAYMENT",proof.Id,"TR",today,3000));
        actor.Set("Creator",null,creator.Id);
        var detail=await service.GetAsync(id);
        var refund=await service.RequestRefundAsync(id,new(Guid.NewGuid(),detail.Order.Revision,payment,50,"FX test",proof.Id));
        actor.Set("Reviewer",null,reviewer.Id);
        var pending = Assert.Single(await portal.MyDonationsAsync(member.Id));
        Assert.True(pending.RefundPending);
        Assert.Equal(3000m, pending.NetTry);
        Assert.Equal(0m, pending.Refunded);
        var review=new OrderRefundReview(account.Id,"FX-REFUND",proof.Id,today,1600);
        await Assert.ThrowsAsync<InvalidOperationException>(()=>service.ConfirmRefundAsync(id,refund,review));
        await new AccountingService(db,tenant,actor).ConfigurePostingAccountAsync(PostingPurpose.FxDifference,"TEST-FX","Synthetic FX difference",proof.Id);
        await service.ConfirmRefundAsync(id,refund,review);
        detail=await service.GetAsync(id);Assert.Equal(50,detail.Order.Confirmed);
        var row=await db.CampaignOrderRefunds.AsNoTracking().SingleAsync(x=>x.Id==refund);
        Assert.Equal(1500,row.ReversedOriginalTry);
        var confirmed = Assert.Single(await portal.MyDonationsAsync(member.Id));
        Assert.False(confirmed.RefundPending);
        Assert.Equal(1500m, confirmed.NetTry);
        Assert.Equal(50m, confirmed.Refunded);
        Assert.Equal(1500,(await db.Donors.AsNoTracking().SingleAsync(x=>x.Id==donor.Id)).TotalDonatedTry);
        var ledger=await db.LedgerEntries.AsNoTracking().Where(x=>x.CashflowEntryId==row.CashflowEntryId).ToListAsync();
        Assert.Equal(1600,ledger.Sum(x=>x.DebitTry));Assert.Equal(1600,ledger.Sum(x=>x.CreditTry));
        Assert.Equal(100,Assert.Single(ledger,x=>x.AccountCode=="TEST-FX").DebitTry);
    }

    [Fact]
    public async Task CurrencyRefundUsesApprovedDifferenceAccount()
    {
        await using var connection=new SqliteConnection("Data Source=:memory:");await connection.OpenAsync();
        var tenant=new TenantContext();var actor=new CurrentUserContext();
        await using var db=new DernekDbContext(new DbContextOptionsBuilder<DernekDbContext>().UseSqlite(connection).Options,tenant);
        await db.Database.EnsureCreatedAsync();
        var t=new Tenant{Code="FX-TENANT",Slug="fx"};db.Tenants.Add(t);await db.SaveChangesAsync();
        await RunFxLifecycleAsync(db,tenant,actor,t.Id);
    }

    [Fact]
    public async Task OrdersUseExistingFinanceForPartialPaymentAndReversal()
    {
        await using var connection=new SqliteConnection("Data Source=:memory:");await connection.OpenAsync();
        var tenant=new TenantContext();var actor=new CurrentUserContext();
        await using var db=new DernekDbContext(new DbContextOptionsBuilder<DernekDbContext>().UseSqlite(connection).Options,tenant);
        await db.Database.EnsureCreatedAsync();
        var t=new Tenant{Code="ORDER-TENANT",Slug="orders"};db.Tenants.Add(t);await db.SaveChangesAsync();
        await RunLifecycleAsync(db,tenant,actor,t.Id);
    }
}
