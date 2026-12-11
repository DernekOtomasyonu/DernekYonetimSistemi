using Dernek.Business.Services;
using Dernek.Common.Enums;
using Dernek.Data.Persistence;
using Dernek.Data.Tenancy;
using Dernek.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Dernek.Tests;

/// <summary>Only run against a newly created, disposable database, never an existing ERP database.</summary>
public sealed class CampaignProviderTests
{
    [PostgreSqlFact]
    public async Task PostgreSqlMigrationAndConcurrency()
    {
        var connection = Environment.GetEnvironmentVariable("DERNEK_TEST_POSTGRESQL");
        Assert.False(string.IsNullOrWhiteSpace(connection));
        var builder = new DbContextOptionsBuilder<DernekDbContext>()
            .UseNpgsql(connection!, o => o.MigrationsAssembly("Dernek.Persistence.PostgreSql"));

        var tenantId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var scope = new TenantContext();
        var actor = new CurrentUserContext();
        actor.Set("Test admin", null, actorId);
        await using var first = new DernekDbContext(builder.Options, scope);
        Assert.StartsWith("dernek_codex_test_", first.Database.GetDbConnection().Database, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(await first.Database.GetAppliedMigrationsAsync());
        await first.Database.MigrateAsync();
        Assert.Empty(await first.Database.GetPendingMigrationsAsync());
        first.Add(new Tenant { Id = tenantId, Code = "TEST", Slug = "test" });
        first.Add(new AppUser { Id = actorId, TenantId = tenantId, Code = "ADMIN", Email = "test@example.invalid", Role = UserRole.TenantAdmin });
        await first.SaveChangesAsync();
        scope.Set(tenantId, null, null);

        var catalog = new CampaignCatalogService(first, scope, actor);
        var today = DateTime.UtcNow.Date;
        var seasonId = await catalog.CreateSeasonAsync(new(Guid.NewGuid(), "Test season", today, today.AddDays(40)));
        await using var second = new DernekDbContext(builder.Options, scope);
        // Both writers observe the same season revision before either commits.
        await first.CampaignSeasons.SingleAsync(x => x.Id == seasonId);
        await second.CampaignSeasons.SingleAsync(x => x.Id == seasonId);
        var input = new CampaignOperationInput(Guid.NewGuid(), null, "First campaign", CampaignAidKind.Other,
            today, today.AddDays(30), "TR", null, 1000, 1, seasonId);
        await new CampaignOperationService(first, scope, actor).CreateAsync(input);
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() =>
            new CampaignOperationService(second, scope, actor).CreateAsync(input with { CommandId = Guid.NewGuid(), Title = "Stale campaign" }));

        await using var verify = new DernekDbContext(builder.Options, scope);
        Assert.Single(await verify.CampaignOperations.ToListAsync());
        Assert.Single(await verify.Campaigns.ToListAsync());
        Assert.Equal(2, await verify.AuditLogs.CountAsync(x => x.TenantId == tenantId));
        Assert.Single(await verify.OperationEvents.Where(x=>x.AggregateId==input.CommandId).ToListAsync());

        var region = await catalog.CreateRegionAsync(new(Guid.NewGuid(), "TR", "Marmara", null, "Europe/Istanbul"));
        // The database must reject a parent relation from a different tenant or country independently of service validation.
        scope.Clear();
        var foreignTenant = Guid.NewGuid();
        first.Add(new Tenant { Id = foreignTenant, Code = "OTHER", Slug = "other" });
        await first.SaveChangesAsync();
        await using var invalid = new DernekDbContext(builder.Options, scope);
        invalid.OperationRegions.Add(new OperationRegion { TenantId = foreignTenant, ParentId = region, CountryCode = "TR",
            Name = "Invalid", NormalizedPath = "invalid", TimeZoneId = "UTC" });
        await Assert.ThrowsAsync<DbUpdateException>(() => invalid.SaveChangesAsync());
        scope.Set(tenantId, null, null);
        await using(var invalidMember=new DernekDbContext(builder.Options,scope))
        {
            invalidMember.Donors.Add(new Donor{TenantId=tenantId,Code="INVALID-MEMBER",Name="Invalid member",MemberId=Guid.NewGuid()});
            await Assert.ThrowsAsync<DbUpdateException>(()=>invalidMember.SaveChangesAsync());
        }
        var profile=new Donor{TenantId=tenantId,Code="D1",Name="Test donor",Country="Türkiye",IdentityNumber="synthetic-id"};
        first.Donors.Add(profile);await first.SaveChangesAsync();
        await using(var duplicate=new DernekDbContext(builder.Options,scope))
        {
            duplicate.Donors.Add(new Donor{TenantId=tenantId,Code="D2",Name="Same identity",Country="Türkiye",IdentityNumber="synthetic-id"});
            await Assert.ThrowsAsync<DbUpdateException>(()=>duplicate.SaveChangesAsync());
        }

        // Rollback rehearsal is restricted to this disposable database. Reapply both additive
        // migrations to an existing campaign and confirm no fabricated historical hash or location.
        await using var migration = new DernekDbContext(builder.Options, scope);
        var previous = migration.Database.GetMigrations().Single(x => x.EndsWith("_CampaignCatalog", StringComparison.Ordinal));
        await migration.GetService<IMigrator>().MigrateAsync(previous);
        Assert.Contains(await migration.Database.GetPendingMigrationsAsync(), x => x.EndsWith("_CampaignAnimalDrafts", StringComparison.Ordinal));
        await migration.Database.MigrateAsync();
        Assert.Empty(await migration.Database.GetPendingMigrationsAsync());
        var preserved = Assert.Single(await migration.CampaignOperations.AsNoTracking().ToListAsync());
        Assert.Equal(input.CommandId, preserved.Id);
        Assert.Equal(seasonId, preserved.SeasonId);
        Assert.Null(preserved.CreationHash);
        Assert.Null(preserved.RegionId);
        Assert.Equal("First campaign", (await migration.Campaigns.AsNoTracking().SingleAsync()).Title);
        Assert.Equal(profile.Id,(await migration.Donors.AsNoTracking().SingleAsync()).Id);
        await Assert.ThrowsAsync<InvalidOperationException>(() => new CampaignOperationService(migration, scope, actor).CreateAsync(input));
        await CampaignOrderTests.RunLifecycleAsync(migration,scope,actor,tenantId);
        var openOrder=await migration.CampaignOrders.AsNoTracking().SingleAsync(x=>x.TenantId==tenantId&&x.Status==CampaignOrderStatus.Open);
        await using var writerA=new DernekDbContext(builder.Options,scope);
        await using var writerB=new DernekDbContext(builder.Options,scope);
        await writerA.CampaignOrders.SingleAsync(x=>x.Id==openOrder.Id);
        await writerB.CampaignOrders.SingleAsync(x=>x.Id==openOrder.Id);
        var serviceA=new CampaignOrderService(writerA,scope,actor,new FinanceService(writerA,scope,actor));
        var serviceB=new CampaignOrderService(writerB,scope,actor,new FinanceService(writerB,scope,actor));
        await serviceA.RecordPaymentAsync(openOrder.Id,new(Guid.NewGuid(),openOrder.Revision,40,CurrencyCode.TRY,DonationChannel.BankTransfer));
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(()=>serviceB.RecordPaymentAsync(openOrder.Id,new(Guid.NewGuid(),openOrder.Revision,40,CurrencyCode.TRY,DonationChannel.BankTransfer)));
        var detail=await serviceA.GetAsync(openOrder.Id);
        Assert.Equal(40m,detail.Order.Pending);
        Assert.Equal(3,detail.Payments.Count);
        await CampaignOrderTests.RunFxLifecycleAsync(migration,scope,actor,tenantId);
        await ProxyAuthorizationTests.RunLifecycleAsync(migration,scope,actor,tenantId);
        var orders=await ShareReservationTests.RunLifecycleAsync(migration,scope,actor,tenantId);
        await using var reserveA=new DernekDbContext(builder.Options,scope);
        await using var reserveB=new DernekDbContext(builder.Options,scope);
        var reservationsA=new ShareReservationService(reserveA,scope,actor);
        var reservationsB=new ShareReservationService(reserveB,scope,actor);
        var revA=(await reservationsA.GetAsync(orders.First)).OrderRevision;
        var revB=(await reservationsB.GetAsync(orders.Second)).OrderRevision;
        async Task<bool> Attempt(ShareReservationService service,Guid id,Guid revision)
        {try{await service.ReserveAsync(id,new(Guid.NewGuid(),revision,30));return true;}catch(InvalidOperationException){return false;}catch(DbUpdateException){return false;}}
        var results=await Task.WhenAll(Attempt(reservationsA,orders.First,revA),Attempt(reservationsB,orders.Second,revB));
        Assert.Single(results,x=>x);
        var held=await migration.CapacityReservations.AsNoTracking().Where(x=>(x.OrderId==orders.First||x.OrderId==orders.Second)&&x.Status==CapacityReservationStatus.Active).ToListAsync();
        Assert.Equal(3,held.Sum(x=>x.Units));
        await SpeciesRuleFundingTests.RunLifecycleAsync(migration,scope,actor,tenantId);
        await CampaignEvidenceReviewTests.RunAsync(migration,scope,actor,tenantId);


    }
}

public sealed class PostgreSqlFactAttribute : FactAttribute
{
    public PostgreSqlFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("DERNEK_TEST_POSTGRESQL")))
            Skip = "Disposable PostgreSQL database not configured.";
    }
}
