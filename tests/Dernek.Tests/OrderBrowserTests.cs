using Dernek.Business.Services;
using Dernek.Common.Enums;
using Dernek.Data.Persistence;
using Dernek.Data.Tenancy;
using Dernek.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Playwright;

namespace Dernek.Tests;

public sealed class OrderBrowserTests
{
    [OrderBrowserFact]
    public async Task MobileEnglishOrderAndPendingPayment()
    {
        var url=new Uri(Environment.GetEnvironmentVariable("DERNEK_TEST_BROWSER_URL")!);
        Assert.True(url.IsLoopback&&url.Scheme=="http");
        var tenant=new TenantContext();var actor=new CurrentUserContext();
        await using var db=new DernekDbContext(new DbContextOptionsBuilder<DernekDbContext>()
            .UseNpgsql(Environment.GetEnvironmentVariable("DERNEK_TEST_BROWSER_DB")!).Options,tenant);
        Assert.StartsWith("dernek_codex_test_",db.Database.GetDbConnection().Database,StringComparison.OrdinalIgnoreCase);
        var account=await db.Users.AsNoTracking().SingleAsync(x=>x.Role==UserRole.TenantAdmin&&x.Email=="kerem.basar@dernekotomasyonu.org.tr");
        var tenantId=account.TenantId!.Value;tenant.Set(tenantId,null,null);actor.Set("Seed admin",null,account.Id);
        var review=new AppUser{TenantId=tenantId,Code="BROWSER-REVIEW",Role=UserRole.TenantAdmin,Email=$"review-{Guid.NewGuid():N}@test.invalid"};
        var proof=new EvidenceDocument{TenantId=tenantId,Code="BROWSER-EVIDENCE",Title="Synthetic browser proof"};
        var donor=new Donor{TenantId=tenantId,Code="BROWSER-ORDER",Name=$"Browser order donor {Guid.NewGuid():N}"[..35]};
        db.AddRange(review,proof,donor);await db.SaveChangesAsync();
        var operations=new CampaignOperationService(db,tenant,actor);var catalog=new CampaignCatalogService(db,tenant,actor);
        var finance=new FinanceService(db,tenant,actor);
        var today=DateTime.UtcNow.Date;
        var title=$"Browser campaign {Guid.NewGuid():N}"[..30];
        var operation=await operations.CreateAsync(new(Guid.NewGuid(),null,title,CampaignAidKind.Other,today,today.AddDays(10),"TR",null,1000,null));
        var product=await catalog.CreateProductAsync(new(Guid.NewGuid(),operation,"Browser product",CampaignProductKind.FixedContribution));
        var price=await catalog.CreatePriceAsync(new(Guid.NewGuid(),product,CurrencyCode.TRY,100,today,today.AddDays(5)));
        var op=(await operations.ListAsync()).Single(x=>x.Id==operation);
        await finance.SetCampaignPermitAsync(op.CampaignId,false,"",null,null,proof.Id);
        actor.Set("Reviewer",null,review.Id);
        await catalog.PublishPriceAsync(price,(await catalog.ListAsync()).Prices.Single(x=>x.Id==price).Revision);
        await operations.ApproveAsync(operation,new((await operations.ListAsync()).Single(x=>x.Id==operation).Revision,proof.Id));

        using var playwright=await Playwright.CreateAsync();
        await using var browser=await playwright.Chromium.LaunchAsync(new(){Headless=true,ExecutablePath=Environment.GetEnvironmentVariable("DERNEK_TEST_BROWSER_EXECUTABLE")});
        await using var context=await browser.NewContextAsync(new(){ViewportSize=new(){Width=390,Height=844},IsMobile=true,HasTouch=true,Locale="tr-TR"});
        var page=await context.NewPageAsync();
        await page.GotoAsync(new Uri(url,"/association/login").AbsoluteUri);
        await Assertions.Expect(page.GetByText("Demo hesabı",new(){Exact=true})).ToBeVisibleAsync();
        await page.Locator("form.login-form button[type=submit]").ClickAsync();
        await page.WaitForURLAsync("**/association");
        await page.GotoAsync(new Uri(url,"/association/modules/donations").AbsoluteUri);
        await Assertions.Expect(page.GetByRole(AriaRole.Heading,new(){Name="Kampanya Siparişleri",Exact=true})).ToBeVisibleAsync();
        await page.GetByLabel("Dil / Language").SelectOptionAsync("en");
        await Assertions.Expect(page.GetByRole(AriaRole.Heading,new(){Name="Campaign orders",Exact=true})).ToBeVisibleAsync();
        await page.GetByRole(AriaRole.Button,new(){Name="New order",Exact=true}).ClickAsync();
        await page.GetByLabel("Search donor",new(){Exact=true}).FillAsync(donor.Name);
        await page.GetByLabel("Donor",new(){Exact=true}).SelectOptionAsync(donor.Id.ToString());
        await page.GetByLabel("Campaign",new(){Exact=true}).SelectOptionAsync(operation.ToString());
        await page.GetByLabel("Product",new(){Exact=true}).SelectOptionAsync(product.ToString());
        await page.GetByLabel("Published price version",new(){Exact=true}).SelectOptionAsync(price.ToString());
        await page.GetByLabel("Quantity",new(){Exact=true}).FillAsync("2");
        await page.GetByRole(AriaRole.Button,new(){Name="Add line",Exact=true}).ClickAsync();
        await page.GetByRole(AriaRole.Button,new(){Name="Save",Exact=true}).ClickAsync();
        await Assertions.Expect(page.GetByText("Order saved.",new(){Exact=true})).ToBeVisibleAsync();
        var row=page.GetByRole(AriaRole.Row).Filter(new(){HasText=donor.Name});
        await row.GetByRole(AriaRole.Button,new(){Name="Details",Exact=true}).ClickAsync();
        await page.GetByRole(AriaRole.Button,new(){Name="Record payment",Exact=true}).ClickAsync();
        await page.GetByLabel("Payment amount",new(){Exact=true}).FillAsync("50");
        await page.GetByRole(AriaRole.Button,new(){Name="Save",Exact=true}).ClickAsync();
        await Assertions.Expect(page.GetByText("Record saved.",new(){Exact=true})).ToBeVisibleAsync();
        var order=await db.CampaignOrders.AsNoTracking().SingleAsync(x=>x.DonorId==donor.Id);
        var payment=await db.CampaignOrderPayments.AsNoTracking().Include(x=>x.Donation).SingleAsync(x=>x.OrderId==order.Id);
        Assert.Equal(200,order.TotalAmount);Assert.Equal(50,payment.Donation.Amount);Assert.Equal(DonationStatus.PendingReconciliation,payment.Donation.Status);
        var dimensions=await page.EvaluateAsync<int[]>("() => [document.documentElement.scrollWidth, document.documentElement.clientWidth]");
        Assert.True(dimensions[0]<=dimensions[1]+1);
    }

    [OrderBrowserFact]
    public async Task MobileAuthorizationEvidenceRecord()
    {
        var url=new Uri(Environment.GetEnvironmentVariable("DERNEK_TEST_BROWSER_URL")!);
        Assert.True(url.IsLoopback&&url.Scheme=="http");
        var tenant=new TenantContext();var actor=new CurrentUserContext();
        await using var db=new DernekDbContext(new DbContextOptionsBuilder<DernekDbContext>()
            .UseNpgsql(Environment.GetEnvironmentVariable("DERNEK_TEST_BROWSER_DB")!).Options,tenant);
        Assert.StartsWith("dernek_codex_test_",db.Database.GetDbConnection().Database,StringComparison.OrdinalIgnoreCase);
        var account=await db.Users.AsNoTracking().SingleAsync(x=>x.Role==UserRole.TenantAdmin&&x.Email=="kerem.basar@dernekotomasyonu.org.tr");
        var id=account.TenantId!.Value;tenant.Set(id,null,null);actor.Set("Seed admin",null,account.Id);
        var reviewer=new AppUser{TenantId=id,Code="PROXY-BROWSER-REVIEW",Role=UserRole.TenantAdmin,Email=$"proxy-{Guid.NewGuid():N}@test.invalid"};
        var evidence=new EvidenceDocument{TenantId=id,Code="PROXY-BROWSER-PROOF",Title=$"Browser evidence {Guid.NewGuid():N}"[..32]};
        var donor=new Donor{TenantId=id,Code="PROXY-BROWSER-DONOR",Name=$"Authorization browser {Guid.NewGuid():N}"[..34]};
        db.AddRange(reviewer,evidence,donor);await db.SaveChangesAsync();
        var operations=new CampaignOperationService(db,tenant,actor);var catalog=new CampaignCatalogService(db,tenant,actor);
        var finance=new FinanceService(db,tenant,actor);var orders=new CampaignOrderService(db,tenant,actor,finance);
        var today=DateTime.UtcNow.Date;
        var opId=await operations.CreateAsync(new(Guid.NewGuid(),null,$"Document test {Guid.NewGuid():N}"[..29],CampaignAidKind.Qurbani,today,today.AddDays(10),"TR",null,1000,2));
        var product=await catalog.CreateProductAsync(new(Guid.NewGuid(),opId,"Draft unit",CampaignProductKind.FixedContribution,2));
        var price=await catalog.CreatePriceAsync(new(Guid.NewGuid(),product,CurrencyCode.TRY,100,today,today.AddDays(5)));
        var op=(await operations.ListAsync()).Single(x=>x.Id==opId);
        await finance.SetCampaignPermitAsync(op.CampaignId,false,"",null,null,evidence.Id);
        actor.Set("Reviewer",null,reviewer.Id);
        await catalog.PublishPriceAsync(price,(await catalog.ListAsync()).Prices.Single(x=>x.Id==price).Revision);
        await operations.ApproveAsync(opId,new((await operations.ListAsync()).Single(x=>x.Id==opId).Revision,evidence.Id));
        actor.Set("Seed admin",null,account.Id);
        var order=await orders.CreateAsync(new(Guid.NewGuid(),donor.Id,opId,CurrencyCode.TRY,[new(product,price,2)]));

        using var playwright=await Playwright.CreateAsync();
        await using var browser=await playwright.Chromium.LaunchAsync(new(){Headless=true,ExecutablePath=Environment.GetEnvironmentVariable("DERNEK_TEST_BROWSER_EXECUTABLE")});
        await using var context=await browser.NewContextAsync(new(){ViewportSize=new(){Width=390,Height=844},IsMobile=true,HasTouch=true,Locale="tr-TR"});
        var page=await context.NewPageAsync();
        await page.GotoAsync(new Uri(url,"/association/login").AbsoluteUri);
        await Assertions.Expect(page.GetByText("Demo hesabı",new(){Exact=true})).ToBeVisibleAsync();
        await page.Locator("form.login-form button[type=submit]").ClickAsync();await page.WaitForURLAsync("**/association");
        await page.GotoAsync(new Uri(url,"/association/modules/donations").AbsoluteUri);
        await page.GetByLabel("Dil / Language").SelectOptionAsync("en");
        await Assertions.Expect(page.GetByRole(AriaRole.Heading,new(){Name="Campaign orders",Exact=true})).ToBeVisibleAsync();
        var row=page.GetByRole(AriaRole.Row).Filter(new(){HasText=donor.Name});
        await row.GetByRole(AriaRole.Button,new(){Name="Details",Exact=true}).ClickAsync();
        await page.GetByRole(AriaRole.Button,new(){Name="Prepare unit identities",Exact=true}).ClickAsync();
        await page.GetByRole(AriaRole.Button,new(){Name="Create reservation",Exact=true}).ClickAsync();
        await page.GetByLabel("Duration (minutes)").FillAsync("30");
        await page.GetByRole(AriaRole.Button,new(){Name="Save",Exact=true}).ClickAsync();
        await Assertions.Expect(page.GetByText("Active",new(){Exact=true}).First).ToBeVisibleAsync();

        await page.GetByRole(AriaRole.Button,new(){Name="New authorization",Exact=true}).ClickAsync();
        await page.GetByRole(AriaRole.Button,new(){Name="Select first 5,000 uncovered units",Exact=true}).ClickAsync();
        await page.GetByLabel("Grantor record reference").FillAsync("Synthetic record");
        await page.GetByLabel("Short document scope").FillAsync("Document coverage test");
        await page.GetByLabel("Archived evidence").SelectOptionAsync(evidence.Id.ToString());
        await page.GetByRole(AriaRole.Button,new(){Name="Save",Exact=true}).ClickAsync();
        await Assertions.Expect(page.GetByText("Pending review",new(){Exact=true})).ToBeVisibleAsync();
        var authorization=await db.ProxyAuthorizations.AsNoTracking().SingleAsync(x=>x.OrderId==order);
        Assert.Equal(ProxyAuthorizationStatus.Pending,authorization.Status);
        Assert.Equal(2,await db.ProxyShares.CountAsync(x=>x.ProxyId==authorization.Id));
        Assert.Empty(await db.CampaignOrderPayments.Where(x=>x.OrderId==order).ToListAsync());
        Assert.Equal(CapacityReservationStatus.Active,(await db.CapacityReservations.AsNoTracking().SingleAsync(x=>x.OrderId==order)).Status);
    }

    [OrderBrowserFact]
    public async Task MobileDocumentedRuleVersion()
    {
        var url=new Uri(Environment.GetEnvironmentVariable("DERNEK_TEST_BROWSER_URL")!);
        Assert.True(url.IsLoopback&&url.Scheme=="http");
        var tenant=new TenantContext();
        await using var db=new DernekDbContext(new DbContextOptionsBuilder<DernekDbContext>()
            .UseNpgsql(Environment.GetEnvironmentVariable("DERNEK_TEST_BROWSER_DB")!).Options,tenant);
        Assert.StartsWith("dernek_codex_test_",db.Database.GetDbConnection().Database,StringComparison.OrdinalIgnoreCase);
        var account=await db.Users.AsNoTracking().SingleAsync(x=>x.Role==UserRole.TenantAdmin&&x.Email=="kerem.basar@dernekotomasyonu.org.tr");
        var id=account.TenantId!.Value;tenant.Set(id,null,null);
        var evidence=new EvidenceDocument{TenantId=id,Code="RULE-BROWSER-PROOF",Title=$"Synthetic rule evidence {Guid.NewGuid():N}"[..34]};
        db.Add(evidence);await db.SaveChangesAsync();
        using var playwright=await Playwright.CreateAsync();
        await using var browser=await playwright.Chromium.LaunchAsync(new(){Headless=true,ExecutablePath=Environment.GetEnvironmentVariable("DERNEK_TEST_BROWSER_EXECUTABLE")});
        await using var context=await browser.NewContextAsync(new(){ViewportSize=new(){Width=390,Height=844},IsMobile=true,HasTouch=true,Locale="tr-TR"});
        var page=await context.NewPageAsync();
        await page.GotoAsync(new Uri(url,"/association/login").AbsoluteUri);
        await Assertions.Expect(page.GetByText("Demo hesabı",new(){Exact=true})).ToBeVisibleAsync();
        await page.Locator("form.login-form button[type=submit]").ClickAsync();await page.WaitForURLAsync("**/association");
        await page.GotoAsync(new Uri(url,"/association/modules/campaigns-funding").AbsoluteUri);
        await page.GetByLabel("Dil / Language").SelectOptionAsync("en");
        await Assertions.Expect(page.GetByRole(AriaRole.Heading,new(){Name="Documented administrative rule versions",Exact=true})).ToBeVisibleAsync();
        await page.GetByRole(AriaRole.Button,new(){Name="New rule version",Exact=true}).ClickAsync();
        await page.GetByLabel("Units recorded in evidence").FillAsync("2");
        await page.GetByLabel("Expert/organization or review evidence").SelectOptionAsync(evidence.Id.ToString());
        await page.GetByRole(AriaRole.Button,new(){Name="Save",Exact=true}).ClickAsync();
        await Assertions.Expect(page.GetByText("Record updated.",new(){Exact=true})).ToBeVisibleAsync();
        var rule=await db.CampaignSpeciesRules.AsNoTracking().SingleAsync(x=>x.EvidenceId==evidence.Id);
        Assert.Equal(SpeciesRuleStatus.Draft,rule.Status);
        Assert.Equal(2,rule.CapacityUnitsPerRecord);
    }
}
public sealed class OrderBrowserFactAttribute:FactAttribute
{
    public OrderBrowserFactAttribute()
    {
        if(string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("DERNEK_TEST_BROWSER_URL"))||
           string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("DERNEK_TEST_BROWSER_DB")))
            Skip="Disposable local browser host and database are required.";
    }
}
