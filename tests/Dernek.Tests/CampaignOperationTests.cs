using Dernek.Business.Services;
using Dernek.Common.Enums;
using Dernek.Data.Persistence;
using Dernek.Data.Tenancy;
using Dernek.Domain.Entities;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Dernek.Tests;

public sealed class CampaignOperationTests : IDisposable
{
    private readonly SqliteConnection connection = new("Data Source=:memory:");
    private readonly TenantContext tenant = new();
    private readonly CurrentUserContext user = new();
    private readonly DernekDbContext db;
    private readonly CampaignOperationService service;
    private readonly Guid tenantId = Guid.NewGuid(), otherTenant = Guid.NewGuid(), creator = Guid.NewGuid(), reviewer = Guid.NewGuid(), evidence = Guid.NewGuid();
    public CampaignOperationTests()
    {
        connection.Open();
        db = new DernekDbContext(new DbContextOptionsBuilder<DernekDbContext>().UseSqlite(connection).Options, tenant);
        db.Database.EnsureCreated();
        db.Tenants.AddRange(new Tenant { Id=tenantId, Code="A", Slug="a" }, new Tenant { Id=otherTenant, Code="B", Slug="b" });
        db.Users.AddRange(new AppUser { Id=creator, TenantId=tenantId, Role=UserRole.TenantAdmin, Code="U1",Email="a@test.invalid" },
            new AppUser { Id=reviewer, TenantId=tenantId, Role=UserRole.TenantAdmin, Code="U2",Email="b@test.invalid" });
        db.EvidenceDocuments.Add(new EvidenceDocument { Id=evidence, TenantId=tenantId, Code="E" });
        db.SaveChanges();
        tenant.Set(tenantId,null,null);user.Set("Creator",null,creator);
        service=new(db,tenant,user);
    }
    private static CampaignOperationInput Input() => new(Guid.NewGuid(),null,"Test campaign",CampaignAidKind.Other,
        DateTime.UtcNow.Date,DateTime.UtcNow.Date.AddDays(30),"TR","Region",1000,10);
    [Fact]
    public async Task Lifecycle_RequiresIndependentReviewerAndEvidence_AndAudits()
    {
        var input=Input();var id=await service.CreateAsync(input);
        Assert.Equal(id,await service.CreateAsync(input));
        var row=Assert.Single(await service.ListAsync());
        Assert.Equal(CampaignOperationStatus.Draft,row.Status);
        var review=new CampaignOperationReview(row.Revision,evidence);
        await Assert.ThrowsAsync<InvalidOperationException>(()=>service.ApproveAsync(id,review));
        user.Set("Reviewer",null,reviewer);
        await Assert.ThrowsAsync<InvalidOperationException>(()=>service.ApproveAsync(id,review));
        var campaign=await db.Campaigns.SingleAsync();
        campaign.RequiresCollectionPermit=false;campaign.PermitEvidenceId=evidence;await db.SaveChangesAsync();
        await service.ApproveAsync(id,review);
        row=Assert.Single(await service.ListAsync());
        Assert.Equal(CampaignOperationStatus.Active,row.Status);
        await Assert.ThrowsAsync<InvalidOperationException>(()=>service.UpdateAsync(id,review.Revision,input));
        await service.CloseAsync(id,new(row.Revision,evidence,"Completed"));
        Assert.Equal(CampaignOperationStatus.Closed,Assert.Single(await service.ListAsync()).Status);
        Assert.NotNull(campaign.ClosedAtUtc);
        Assert.Equal(3,await db.AuditLogs.CountAsync(x=>x.TenantId==tenantId));
        Assert.Equal(3,await db.OperationEvents.CountAsync(x=>x.TenantId==tenantId));
        Assert.All(await db.OperationEvents.ToListAsync(),x=>Assert.Null(x.ProcessedAtUtc));
    }
    [Fact]
    public async Task Scope_FailsClosedAndRejectsCrossTenant()
    {
        await service.CreateAsync(Input());
        tenant.Clear();
        await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.ListAsync());
        tenant.Set(otherTenant,null,null);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.ListAsync());
    }
    [Fact]
    public async Task InvalidDatesAndStaleRevisionRejected()
    {
        var input=Input();
        await Assert.ThrowsAsync<InvalidOperationException>(()=>service.CreateAsync(input with { EndUtc=input.StartUtc }));
        var id=await service.CreateAsync(input);
        var row=Assert.Single(await service.ListAsync());
        await service.UpdateAsync(id,row.Revision,input with {Title="Updated"});
        await Assert.ThrowsAsync<InvalidOperationException>(()=>service.UpdateAsync(id,row.Revision,input));
        Assert.Equal("Updated",Assert.Single(await service.ListAsync()).Title);
    }
    [Fact]
    public async Task Catalog_SeasonProductAndPriceVersionGuards()
    {
        var catalog=new CampaignCatalogService(db,tenant,user);
        var date=DateTime.UtcNow.Date;
        var seasonInput=new SeasonInput(Guid.NewGuid(),"Campaign season",date,date.AddDays(45));
        var season=await catalog.CreateSeasonAsync(seasonInput);
        Assert.Equal(season,await catalog.CreateSeasonAsync(seasonInput));
        var row=(await catalog.ListAsync()).Seasons.Single();
        await Assert.ThrowsAsync<InvalidOperationException>(()=>catalog.SetSeasonStatusAsync(season,row.Revision,false));
        user.Set("Reviewer",null,reviewer);await catalog.SetSeasonStatusAsync(season,row.Revision,false);
        user.Set("Creator",null,creator);
        var operation=await service.CreateAsync(Input() with {SeasonId=season});
        var product=await catalog.CreateProductAsync(new(Guid.NewGuid(),operation,"Fixed aid contribution",CampaignProductKind.FixedContribution));
        var price=await catalog.CreatePriceAsync(new(Guid.NewGuid(),product,CurrencyCode.TRY,500,date,date.AddDays(15)));
        var priceRow=(await catalog.ListAsync()).Prices.Single();
        await Assert.ThrowsAsync<InvalidOperationException>(()=>catalog.PublishPriceAsync(price,priceRow.Revision));
        user.Set("Reviewer",null,reviewer);await catalog.PublishPriceAsync(price,priceRow.Revision);
        user.Set("Creator",null,creator);
        var overlap=await catalog.CreatePriceAsync(new(Guid.NewGuid(),product,CurrencyCode.TRY,700,date.AddDays(5),date.AddDays(20)));
        var overlapRow=(await catalog.ListAsync()).Prices.Single(x=>x.Id==overlap);
        user.Set("Reviewer",null,reviewer);
        await Assert.ThrowsAsync<InvalidOperationException>(()=>catalog.PublishPriceAsync(overlap,overlapRow.Revision));
        Assert.Equal(500,(await catalog.ListAsync()).Prices.Single(x=>x.Status==CampaignPriceStatus.Published).Amount);
        await Assert.ThrowsAsync<InvalidOperationException>(()=>catalog.QuoteAsync(product,CurrencyCode.TRY,2));
        var op=(await service.ListAsync()).Single();
        var campaign=await db.Campaigns.SingleAsync();campaign.RequiresCollectionPermit=false;campaign.PermitEvidenceId=evidence;await db.SaveChangesAsync();
        await service.ApproveAsync(operation,new(op.Revision,evidence));
        var quote=await catalog.QuoteAsync(product,CurrencyCode.TRY,2);
        Assert.Equal(1000,quote.TotalAmount);Assert.Equal(price,quote.PriceId);
        var published=(await catalog.ListAsync()).Prices.Single(x=>x.Id==price);
        await Assert.ThrowsAsync<InvalidOperationException>(()=>catalog.UpdatePriceAsync(price,published.Revision,new(Guid.NewGuid(),product,CurrencyCode.TRY,600,date,date.AddDays(15))));
        var seasonRevision=(await catalog.ListAsync()).Seasons.Single().Revision;
        await Assert.ThrowsAsync<InvalidOperationException>(()=>catalog.SetSeasonStatusAsync(season,seasonRevision,true));
        tenant.Set(otherTenant,null,null);await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>catalog.ListAsync());
    }

    [Fact]
    public async Task CampaignCreation_InvalidatesSeasonRevisionAndRejectsStaleClose()
    {
        var catalog=new CampaignCatalogService(db,tenant,user);
        var date=DateTime.UtcNow.Date;
        var season=await catalog.CreateSeasonAsync(new(Guid.NewGuid(),"Season",date,date.AddDays(45)));
        var draft=(await catalog.ListAsync()).Seasons.Single();
        user.Set("Reviewer",null,reviewer);
        await catalog.SetSeasonStatusAsync(season,draft.Revision,false);
        var active=(await catalog.ListAsync()).Seasons.Single();
        var input=Input() with {SeasonId=season};
        await service.CreateAsync(input);
        var updated=(await catalog.ListAsync()).Seasons.Single();
        Assert.NotEqual(active.Revision,updated.Revision);
        await Assert.ThrowsAsync<InvalidOperationException>(()=>catalog.SetSeasonStatusAsync(season,active.Revision,true));
        await Assert.ThrowsAsync<InvalidOperationException>(()=>catalog.SetSeasonStatusAsync(season,updated.Revision,true));
        await service.CreateAsync(input);
        Assert.Equal(updated.Revision,(await catalog.ListAsync()).Seasons.Single().Revision);
    }

    [Fact]
    public async Task ProductChanges_InvalidateCampaignAndPriceCreationInvalidatesProduct()
    {
        var catalog=new CampaignCatalogService(db,tenant,user);
        var operation=await service.CreateAsync(Input());
        var product=await catalog.CreateProductAsync(new(Guid.NewGuid(),operation,"Contribution",CampaignProductKind.FixedContribution));
        var oldProduct=(await catalog.ListAsync()).Products.Single();
        var oldOperation=(await service.ListAsync()).Single();
        await catalog.SetProductEnabledAsync(product,oldProduct.Revision,false);
        Assert.NotEqual(oldOperation.Revision,(await service.ListAsync()).Single().Revision);
        var disabled=(await catalog.ListAsync()).Products.Single();
        await catalog.SetProductEnabledAsync(product,disabled.Revision,true);
        var enabled=(await catalog.ListAsync()).Products.Single();
        var date=DateTime.UtcNow.Date;
        await catalog.CreatePriceAsync(new(Guid.NewGuid(),product,CurrencyCode.TRY,100,date,date.AddDays(5)));
        Assert.NotEqual(enabled.Revision,(await catalog.ListAsync()).Products.Single().Revision);
        await Assert.ThrowsAsync<InvalidOperationException>(()=>catalog.SetProductEnabledAsync(product,enabled.Revision,false));
    }

    [Fact]
    public async Task CreationReplayPreservesOriginalInputAfterEdit()
    {
        var input = Input();
        var id = await service.CreateAsync(input);
        var row = Assert.Single(await service.ListAsync());
        await service.UpdateAsync(id, row.Revision, input with { Title = "Edited" });
        Assert.Equal(id, await service.CreateAsync(input));
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.CreateAsync(input with { Title = "Edited" }));
        Assert.Equal("Edited", Assert.Single(await service.ListAsync()).Title);
        Assert.Equal(2, await db.AuditLogs.CountAsync(x => x.TenantId == tenantId));
    }

    [Fact]
    public async Task PermitChangeInvalidatesApprovalRevisionAndCannotChangeApprovedCampaign()
    {
        var id = await service.CreateAsync(Input());
        var row = Assert.Single(await service.ListAsync());
        var finance = new FinanceService(db, tenant, user);
        await finance.SetCampaignPermitAsync(row.CampaignId, false, "", null, null, evidence);
        var updated = Assert.Single(await service.ListAsync());
        Assert.NotEqual(row.Revision, updated.Revision);
        user.Set("Reviewer", null, reviewer);
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.ApproveAsync(id, new(row.Revision, evidence)));
        await service.ApproveAsync(id, new(updated.Revision, evidence));
        await Assert.ThrowsAsync<InvalidOperationException>(() => finance.SetCampaignPermitAsync(row.CampaignId, false, "", null, null, evidence));
        Assert.Equal(CampaignOperationStatus.Active, Assert.Single(await service.ListAsync()).Status);
    }

    [Fact]
    public async Task RegionCatalogEnforcesCountryParentTenantAndCampaignLink()
    {
        var catalog = new CampaignCatalogService(db, tenant, user);
        var input = new RegionInput(Guid.NewGuid(), "TR", "Marmara", null, "Europe/Istanbul");
        var parent = await catalog.CreateRegionAsync(input);
        Assert.Equal(parent, await catalog.CreateRegionAsync(input));
        await Assert.ThrowsAsync<InvalidOperationException>(() => catalog.CreateRegionAsync(input with { CommandId = Guid.NewGuid(), Name = "marmara" }));
        await Assert.ThrowsAsync<InvalidOperationException>(() => catalog.CreateRegionAsync(new(Guid.NewGuid(), "DE", "Test", parent, "Europe/Berlin")));
        await Assert.ThrowsAsync<InvalidOperationException>(() => catalog.CreateRegionAsync(new(Guid.NewGuid(), "XX", "Test", null, "UTC")));
        var child = await catalog.CreateRegionAsync(new(Guid.NewGuid(), "TR", "İstanbul", parent, "Europe/Istanbul"));
        var id = await service.CreateAsync(Input() with { RegionId = child });
        var campaign = Assert.Single(await service.ListAsync());
        Assert.Equal(id, campaign.Id);
        Assert.Equal(child, campaign.RegionId);
        Assert.Equal("TR", campaign.Country);
        Assert.Equal("İstanbul", campaign.Region);
        tenant.Set(otherTenant, null, null);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => catalog.ListAsync());
    }

    [Fact]
    public async Task SiteAndOutboxReuseTenantRegionAndBranch()
    {
        var catalog = new CampaignCatalogService(db, tenant, user);
        var region = await catalog.CreateRegionAsync(new(Guid.NewGuid(), "TR", "Marmara", null, "Europe/Istanbul"));
        var branch = new Branch { TenantId = tenantId, Name = "Merkez", Code = "B" };
        var foreignBranch = new Branch { TenantId = otherTenant, Name = "Other", Code = "F" };
        db.AddRange(branch, foreignBranch); await db.SaveChangesAsync();
        await Assert.ThrowsAsync<InvalidOperationException>(() => catalog.CreateSiteAsync(new(Guid.NewGuid(), region, foreignBranch.Id, "Site", null)));
        var input = new SiteInput(Guid.NewGuid(), region, branch.Id, "Site", null);
        var id = await catalog.CreateSiteAsync(input);
        Assert.Equal(id, await catalog.CreateSiteAsync(input));
        var site = Assert.Single((await catalog.ListAsync()).Sites);
        Assert.True(site.Active);
        Assert.Equal("Europe/Istanbul", site.TimeZoneId);
        Assert.Equal(branch.Id, site.BranchId);
        await catalog.SetSiteStatusAsync(id, new(site.Revision, false));
        await Assert.ThrowsAsync<InvalidOperationException>(() => catalog.SetSiteStatusAsync(id, new(site.Revision, true)));
        Assert.False(Assert.Single((await catalog.ListAsync()).Sites).Active);
        var events = await db.OperationEvents.AsNoTracking().Where(x => x.AggregateId == id).ToListAsync();
        Assert.Equal(2, events.Count);
        Assert.Contains(events, x => x.Kind == OperationEventKind.SiteCreated);
        Assert.Contains(events, x => x.Kind == OperationEventKind.SiteStatusChanged);
        Assert.All(events, x => { Assert.Equal(tenantId,x.TenantId); Assert.Null(x.ProcessedAtUtc); });
    }

    public void Dispose(){db.Dispose();connection.Dispose();}
}
