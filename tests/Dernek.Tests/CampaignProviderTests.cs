using Dernek.Business.Services;
using Dernek.Business.Dtos;
using Dernek.Common.Enums;
using Dernek.Data.Persistence;
using Dernek.Data.Tenancy;
using Dernek.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Dernek.Tests;

/// <summary>Only run against a newly created, disposable database, never an existing ERP database.</summary>
public sealed class CampaignProviderTests(Xunit.Abstractions.ITestOutputHelper output)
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
        await VerifyFieldGroupAsync(migration, scope, actor, tenantId);
        await VerifySharedAnimalAsync(migration, scope, actor, tenantId);
        await CampaignEvidenceReviewTests.RunAsync(migration,scope,actor,tenantId);
        await VerifyEventParticipationAsync(builder.Options, scope, tenantId, actorId);
        await VerifyManualQurbaniGroupsAsync(migration, scope, actor, tenantId, actorId);
        foreach (var scenario in Enum.GetValues<QurbaniDistributionTests.MovementCase>())
            await QurbaniDistributionTests.RunAsync(builder.Options, scenario);
        await QurbaniDistributionTests.ReviewAsync(builder.Options);
        await VerifySimultaneousDonationsAsync(builder.Options, scope, tenantId, actorId);
        await VerifyOperationalRetriesAsync(builder.Options, scope, tenantId, actorId);
        await VerifyLargePlanAsync(builder.Options, scope, tenantId);
    }

    private static async Task VerifyOperationalRetriesAsync(DbContextOptions<DernekDbContext> options, TenantContext scope,
        Guid tenantId, Guid actorId)
    {
        await using var left = new DernekDbContext(options, scope);
        await using var right = new DernekDbContext(options, scope);
        var actor = new CurrentUserContext();
        actor.Set("Test", null, actorId);
        AidService Aid(DernekDbContext db) => new(db, scope, actor, new FinanceService(db, scope, actor));
        var service = Aid(left);
        await service.AddInventoryAsync(new("Gıda", "Depo", InventoryCategory.FoodParcel, 20, "adet", "TEST-LOT", DateTime.UtcNow.AddDays(1)));
        var item = Assert.Single(await service.ListInventoryAsync(), x => x.LotCode == "TEST-LOT");
        var command = Guid.NewGuid();
        await Task.WhenAll(service.DispatchStockAsync(item.Id, 7, "Test", commandId: command),
            Aid(right).DispatchStockAsync(item.Id, 7, "Test", commandId: command));
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.DispatchStockAsync(item.Id, 4, "Test", commandId: command));
        Assert.Equal(13, (await service.ListInventoryAsync()).Single(x => x.Id == item.Id).StockQty);
        Assert.Single(await service.ListInventoryMovementsAsync(), m => m.InventoryId == item.Id && m.Kind == InventoryMovementKind.Dispatch);
        var staff = new HrStaff { TenantId = tenantId, Code = "SA-TEST", FullName = "Test" };
        left.Add(staff);
        await left.SaveChangesAsync();
        await service.AddSocialAidAsync(new(AidKind.InKindAid, "Grup", "Gıda", "Türkiye", "Ankara", "1 adet",
            100, DateTime.UtcNow, staff.Id, "TEST-SA"));
        var row = Assert.Single(await service.ListSocialAidAsync(), x => x.ReceiptNo == "TEST-SA");
        await Task.WhenAll(service.ConfirmSocialAidAsync(row.Id), Aid(right).ConfirmSocialAidAsync(row.Id));
        Assert.Equal(ProofStatus.Delivered, (await service.ListSocialAidAsync()).Single(x => x.Id == row.Id).ProofStatus);
        Assert.Equal(2, await left.AuditLogs.CountAsync(x => x.TenantId == tenantId && x.Action.StartsWith(row.Code)));
        var tasks = new DigitalEnterpriseService(left, scope, actor);
        await tasks.AddTaskAsync("İnceleme", "Teslim");
        var task = Assert.Single(await tasks.ListTasksAsync(), x => x.Title == "İnceleme");
        await Task.WhenAll(tasks.SetTaskCompletedAsync(task.Id, true),
            new DigitalEnterpriseService(right, scope, actor).SetTaskCompletedAsync(task.Id, true));
        Assert.True((await tasks.ListTasksAsync()).Single(x => x.Id == task.Id).Completed);
        Assert.Single(await left.AuditLogs.Where(x => x.TenantId == tenantId && x.Action.StartsWith(task.Code) && x.Action.EndsWith("tamamlandı")).ToListAsync());
    }

    private static async Task VerifySimultaneousDonationsAsync(DbContextOptions<DernekDbContext> options, TenantContext scope,
        Guid tenant, Guid actorId)
    {
        await using var db = new DernekDbContext(options, scope);
        var donor = await db.Donors.AsNoTracking().SingleAsync(d => d.TenantId == tenant && d.Code == "HOLDER-1");
        var donation = new NewDonationDto("", "Genel Bağış", 90.10m, CurrencyCode.TRY, DonationRestriction.Unrestricted,
            FundingMode.Flexible, donor.Id, Channel: DonationChannel.BankTransfer, CommandId: Guid.NewGuid());
        var record = new NewQurbaniDto("", "", QurbaniPeriod.EidAlAdha, QurbaniType.Obligatory,
            "Türkiye", "Ankara", 3, 100.01m, donor.Id, DonationChannel.BankTransfer, Guid.NewGuid());
        async Task<Guid> SubmitAsync()
        {
            await using var session = new DernekDbContext(options, scope);
            var actor = new CurrentUserContext();
            actor.Set("Operator", null, actorId);
            var finance = new FinanceService(session, scope, actor);
            await finance.AddDonationAsync(donation);
            return await new AidService(session, scope, actor, finance).AddQurbaniAsync(record);
        }
        var results = await Task.WhenAll(SubmitAsync(), SubmitAsync(), SubmitAsync());
        Assert.All(results, id => Assert.Equal(record.CommandId, id));
        var rows = await db.Donations.AsNoTracking().Where(d => d.TenantId == tenant &&
            (d.Id == donation.CommandId || d.QurbaniRecordId == record.CommandId)).ToListAsync();
        Assert.Equal(2, rows.Count);
        Assert.Equal(190.11m, rows.Sum(x => x.Amount));
        Assert.Equal(2, rows.Select(d => d.ReceiptNo).Distinct().Count());
        var keys = rows.Select(d => d.Id).ToArray();
        Assert.Equal(2, await db.CashflowEntries.CountAsync(c => c.TenantId == tenant && c.DonationId != null &&
            keys.Contains(c.DonationId.Value) && c.Status == MovementStatus.Pending));
    }

    private async Task VerifyLargePlanAsync(DbContextOptions<DernekDbContext> options, TenantContext scope, Guid tenant)
    {
        const int holders = 100, quantity = 50, total = holders * quantity, capacity = 7;
        const int animalCount = (total + capacity - 1) / capacity;
        await using var db = new DernekDbContext(options, scope);
        var reference = await db.CampaignAnimals.AsNoTracking().SingleAsync(a => a.TenantId == tenant && a.Tag == "ORTAK-5");
        var now = DateTime.UtcNow;
        var product = new CampaignProduct { TenantId = tenant, OperationId = reference.OperationId, Title = "Toplu hisse",
            SpeciesRuleId = reference.SpeciesRuleId, CapacityUnits = total };
        var price = new CampaignPrice { TenantId = tenant, ProductId = product.Id, Amount = 100, StartUtc = now.AddDays(-1), EndUtc = now.AddDays(1) };
        db.AddRange(product, price);
        for (var i = 0; i < holders; i++)
        {
            var donor = new Donor { TenantId = tenant, Name = $"Toplu {i}", Code = $"BULK-{i}" };
            var order = new CampaignOrder { TenantId = tenant, DonorId = donor.Id, OperationId = reference.OperationId,
                Status = CampaignOrderStatus.Settled, TotalAmount = quantity * price.Amount, Code = $"ORDER-{i}" };
            var line = new CampaignOrderLine { TenantId = tenant, OrderId = order.Id, OperationId = reference.OperationId,
                ProductId = product.Id, PriceId = price.Id, ProductTitle = product.Title, Quantity = quantity, UnitAmount = price.Amount,
                LineTotal = order.TotalAmount, RuleCapacitySnapshot = capacity, SpeciesRuleId = reference.SpeciesRuleId };
            var proxy = new ProxyAuthorization { TenantId = tenant, OrderId = order.Id, EvidenceId = reference.EvidenceId,
                GrantedAtUtc = now, Status = ProxyAuthorizationStatus.Verified };
            db.AddRange(donor, order, line, proxy, new CapacityReservation { TenantId = tenant, OrderId = order.Id, OrderLineId = line.Id,
                ProductId = product.Id, OperationId = reference.OperationId, CommandId = Guid.NewGuid(), Units = quantity,
                RequestedTtlMinutes = 30, Status = CapacityReservationStatus.Converted });
            for (var number = 1; number <= quantity; number++)
                db.Add(new CampaignShare { TenantId = tenant, OrderId = order.Id, OrderLineId = line.Id, UnitNumber = number,
                    ActiveProxyId = proxy.Id, Status = CampaignShareStatus.Eligible, Code = $"BULK-{i}-{number}" });
        }
        for (var i = 0; i < animalCount; i++)
        {
            var animal = new CampaignAnimal { TenantId = tenant, OperationId = reference.OperationId, ProductId = product.Id, SiteId = reference.SiteId,
                Tag = $"BULK-{i:D4}", SpeciesRuleId = reference.SpeciesRuleId, CreatedBy = reference.CreatedBy, ApprovedBy = reference.ApprovedBy,
                ApprovedAtUtc = now, EvidenceId = reference.EvidenceId, ReviewerMandateId = reference.ReviewerMandateId,
                ReviewEvidenceId = reference.ReviewEvidenceId, CapacitySnapshot = capacity };
            db.Add(animal);
            for (var n = 1; n <= capacity; n++)
                db.Add(new CampaignAnimalSlot { TenantId = tenant, AnimalId = animal.Id, Number = n });
        }
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        var actor = new CurrentUserContext();
        actor.Set("Creator", null, reference.CreatedBy);
        var plans = new CampaignAllocationService(db, new CampaignAnimalService(db, scope, actor), scope, actor);
        var timer = System.Diagnostics.Stopwatch.StartNew();
        var plan = await plans.CreateAsync(new(Guid.NewGuid(), reference.OperationId));
        var page = await plans.GetAsync(plan);
        output.WriteLine($"5000-share draft and preview {timer.ElapsedMilliseconds} ms");
        Assert.Equal(total, page.Summary.Proposed);
        Assert.Equal(100, page.Items.Count);
        Assert.Empty(page.Items.Select(i => i.Id).Intersect((await plans.GetAsync(plan, 100)).Items.Select(i => i.Id)));
        db.ChangeTracker.Clear();
        actor.Set("Reviewer", null, reference.ApprovedBy);
        timer.Restart();
        await plans.TransitionAsync(plan, page.Summary.Plan.Revision, AllocationPlanStatus.Approved);
        var revision = (await plans.GetAsync(plan)).Summary.Plan.Revision;
        await plans.TransitionAsync(plan, revision, AllocationPlanStatus.Committed);
        await plans.TransitionAsync(plan, revision, AllocationPlanStatus.Committed);
        output.WriteLine($"5000-share approval, commitment and replay {timer.ElapsedMilliseconds} ms");
        Assert.Equal(animalCount, await db.Set<OperationFieldTask>().CountAsync(t => t.TenantId == tenant && t.PlanId == plan));
        timer.Restart();
        var roster = (await plans.RosterAsync(reference.OperationId)).Where(row => row.Product == product.Title).ToList();
        output.WriteLine($"5000-share roster {timer.ElapsedMilliseconds} ms");
        Assert.Equal(total, roster.Count);
        Assert.Equal(total, roster.Select(row => row.Id).Distinct().Count());
        Assert.Equal(total, roster.Select(row => (row.Animal, row.Position)).Distinct().Count());
        Assert.All(roster.GroupBy(row => row.Animal), group => Assert.InRange(group.Count(), 1, capacity));
        Assert.All(roster.GroupBy(row => row.DonorId), group => Assert.Equal(quantity, group.Count()));

        // Gerçek ekip kapasitesi içinde üç görev atanır. Diğer 712 görev personele görünmemeli.
        var registry = new CampaignAnimalService(db, scope, actor);
        var staff = new FieldStaffService(db, registry, scope, actor, new Microsoft.AspNetCore.DataProtection.EphemeralDataProtectionProvider());
        var tasks = new FieldTaskService(db, registry, staff);
        var grant = await db.Set<FieldStaffGrant>().AsNoTracking().SingleAsync(g => g.TenantId == tenant &&
            g.OperationId == reference.OperationId && g.SiteId == reference.SiteId && g.ExpectedTelegramId == 101);
        var assigned = await db.Set<OperationFieldTask>().AsNoTracking().Where(t => t.TenantId == tenant && t.PlanId == plan)
            .OrderBy(t => t.Id).Take(3).ToListAsync();
        foreach (var task in assigned)
            await tasks.ManageAsync(task.Id, new(Guid.NewGuid(), task.Revision, FieldTaskState.Assigned, GrantId: grant.Id));
        timer.Restart();
        var visible = (await tasks.MineAsync(tenant, grant.ExpectedTelegramId))
            .Where(t => t.AnimalTag.StartsWith("BULK-", StringComparison.Ordinal)).ToList();
        output.WriteLine($"5000-share field assignments {timer.ElapsedMilliseconds} ms");
        Assert.Equal(assigned.Select(t => t.Id).Order(), visible.Select(t => t.Id).Order());
        foreach (var task in visible)
        {
            Assert.False(task.RequiresReview);
            var expected = roster.Where(row => row.Animal == task.AnimalTag).OrderBy(row => row.Position).ToList();
            Assert.NotEmpty(expected);
            Assert.Equal(expected.Select(row => row.Code), task.Shares!.Select(s => s.ShareCode));
            Assert.Equal(expected.Select(row => row.Donor), task.Shares!.Select(s => s.Donor));
            Assert.All(task.Shares!, s => Assert.True(s.Eligible));
        }
    }

    private static async Task VerifyManualQurbaniGroupsAsync(DernekDbContext db, TenantContext scope, CurrentUserContext actor, Guid tenantId, Guid adminId)
    {
        actor.Set("Test admin", null, adminId);
        var donors = Enumerable.Range(1, 5).Select(i => new QurbaniRecord { TenantId = tenantId, Code = $"DIRECT-{i}",
            DonorName = $"Bağışçı {i}", Country = "KE", Region = "Nairobi", Shares = i == 1 ? 2 : 1, AmountTry = i == 1 ? 200 : 100,
            SlaughterDate = DateTime.UtcNow, QurbaniType = QurbaniType.Obligatory, Period = QurbaniPeriod.EidAlAdha }).ToArray();
        db.AddRange(donors);
        await db.SaveChangesAsync();
        var aid = new AidService(db, scope, actor, new FinanceService(db, scope, actor));
        var input = new QurbaniGroupInput(Guid.NewGuid(), null, "Elle oluşturulan grup", CampaignSpeciesKind.LargeLivestock,
            donors.ToDictionary(d => d.Id, _ => 1));
        await Assert.ThrowsAsync<InvalidOperationException>(() => aid.SaveQurbaniGroupAsync(input with { Species = CampaignSpeciesKind.SmallLivestock }));
        await Assert.ThrowsAsync<InvalidOperationException>(() => aid.SaveQurbaniGroupAsync(input with { Shares = new Dictionary<Guid, int> { [donors[0].Id] = 8 } }));
        await aid.SaveQurbaniGroupAsync(input);
        await aid.SaveQurbaniGroupAsync(input);
        var view = await aid.QurbaniGroupsAsync();
        var group = Assert.Single(view.Groups);
        Assert.Equal(7, group.Capacity);
        Assert.Equal(5, group.Members.Select(m => m.QurbaniRecordId).Distinct().Count());
        Assert.Equal(1, Assert.Single(view.Pending).Available);
        await Assert.ThrowsAsync<InvalidOperationException>(() => aid.SaveQurbaniGroupAsync(input with { Id = Guid.NewGuid() }));

        var shares = input.Shares.ToDictionary(pair => pair.Key, pair => pair.Value);
        shares.Remove(donors[4].Id);
        shares[donors[0].Id] = 2;
        await aid.SaveQurbaniGroupAsync(input with { Revision = group.Revision, Shares = shares });
        view = await aid.QurbaniGroupsAsync();
        Assert.Equal(donors[4].Id, Assert.Single(view.Pending).Record.Id);
        Assert.Equal(new[] { 1, 2 }, Assert.Single(view.Groups).Members.Where(m => m.QurbaniRecordId == donors[0].Id)
            .Select(m => m.ShareNumber).Order().ToArray());
        var small = new QurbaniGroupInput(Guid.NewGuid(), null, "", CampaignSpeciesKind.SmallLivestock,
            new Dictionary<Guid, int> { [donors[4].Id] = 1 });
        await aid.SaveQurbaniGroupAsync(small);
        var smallGroup = (await aid.QurbaniGroupsAsync()).Groups.Single(g => g.Id == small.Id);
        Assert.Equal(1, smallGroup.Capacity);
        Assert.Single(smallGroup.Members);
    }

    private static async Task VerifyEventParticipationAsync(DbContextOptions<DernekDbContext> options, TenantContext scope, Guid tenantId, Guid adminId)
    {
        await using var db = new DernekDbContext(options, scope);
        var person = new Member { TenantId = tenantId, FullName = "Katılım test üyesi", Code = "ATT-MEMBER" };
        var login = new AppUser { TenantId = tenantId, MemberId = person.Id, Role = UserRole.Member, Email = "attendance@example.invalid", Code = "ATT-LOGIN" };
        var project = new ProjectEvent { TenantId = tenantId, Title = "Katılım testi", Capacity = 2, Participants = 45 };
        db.AddRange(person, login, project);
        await db.SaveChangesAsync();
        var actor = new CurrentUserContext();
        actor.Set("Üye", null, login.Id);
        ProjectService Service(DernekDbContext context) => new(context, scope, actor, new FinanceService(context, scope, actor));
        var service = Service(db);
        Assert.Equal(0, (await service.ListAsync()).Single(p => p.Id == project.Id).Participants);
        await using var other = new DernekDbContext(options, scope);
        await Task.WhenAll(service.JoinAsync(project.Id), Service(other).JoinAsync(project.Id));
        Assert.Contains(project.Id, await service.MyJoinedProjectsAsync());
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ReportAsync(project.Id));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ContributeForMemberAsync(project.Id, 50, FundingMode.Flexible, Guid.NewGuid()));
        await service.ContributeForMemberAsync(project.Id, 50, FundingMode.Flexible, person.Id);
        actor.Set("Yönetici", null, adminId);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.JoinAsync(project.Id));
        var report = await service.ReportAsync(project.Id);
        Assert.Equal(1, report.Project.Participants);
        Assert.Equal(1, (await service.ListAsync()).Single(p => p.Id == project.Id).Participants);
        Assert.Equal(person.Id, Assert.Single(report.Attendance).MemberId);
        var donation = Assert.Single(report.Donations);
        Assert.Equal(person.Id, donation.MemberId);
        Assert.Equal(50m, donation.Amount);
        Assert.Equal(DonationStatus.PendingReconciliation, donation.Status);
        scope.Set(Guid.NewGuid(), null, null);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ReportAsync(project.Id));
        scope.Set(tenantId, null, null);
    }

    private static async Task VerifySharedAnimalAsync(DernekDbContext db, TenantContext scope, CurrentUserContext actor, Guid tenant)
    {
        var source = await db.CampaignAnimals.SingleAsync(a => a.TenantId == tenant && a.Tag == "TEST-1");
        var creator = await db.Users.SingleAsync(u => u.TenantId == tenant && u.Code == "RULE-CREATOR");
        var reviewer = await db.Users.SingleAsync(u => u.TenantId == tenant && u.Code == "RULE-REVIEWER");
        var grant = await db.Set<FieldStaffGrant>().SingleAsync(g => g.TenantId == tenant && g.ExpectedTelegramId == 101);
        var team = await db.Set<OperationFieldTeam>().SingleAsync(t => t.TenantId == tenant && t.Id == grant.FieldTeamId);
        team.Capacity = 10;
        var now = DateTime.UtcNow;
        var rule = new CampaignSpeciesRule { TenantId = tenant, Species = CampaignSpeciesKind.LargeLivestock, CapacityUnitsPerRecord = 7,
            Version = 1, EvidenceId = source.EvidenceId, CreatedBy = creator.Id, ApprovedBy = reviewer.Id, Status = SpeciesRuleStatus.Approved };
        var product = new CampaignProduct { TenantId = tenant, OperationId = source.OperationId, Title = "Ortak hisse", SpeciesRuleId = rule.Id, CapacityUnits = 7 };
        var price = new CampaignPrice { TenantId = tenant, ProductId = product.Id, Amount = 100, StartUtc = now.AddDays(-1), EndUtc = now.AddDays(1) };
        var animal = new CampaignAnimal { TenantId = tenant, OperationId = source.OperationId, ProductId = product.Id, SiteId = source.SiteId,
            Tag = "ORTAK-5", SpeciesRuleId = rule.Id, CreatedBy = creator.Id, ApprovedBy = reviewer.Id, ApprovedAtUtc = now,
            EvidenceId = source.EvidenceId, ReviewerMandateId = source.EvidenceId, ReviewEvidenceId = source.EvidenceId, CapacitySnapshot = 7 };
        db.AddRange(rule, product, price);
        var expected = new HashSet<Guid>();
        CampaignOrder? unpaidOrder = null;
        var holder = new Member { TenantId = tenant, Code = "HOLDER", FullName = "Hak sahibi" };
        var other = new Member { TenantId = tenant, Code = "OTHER", FullName = "Diğer üye" };
        var login = new AppUser { TenantId = tenant, MemberId = holder.Id, Role = UserRole.Member, Code = "HOLDER", Email = "holder@test.invalid" };
        var outsider = new AppUser { TenantId = tenant, MemberId = other.Id, Role = UserRole.Member, Code = "OTHER", Email = "other@test.invalid" };
        db.AddRange(holder, other, login, outsider, new Donor { TenantId = tenant, Code = "OTHER", Name = "Diğer", MemberId = other.Id });
        for (var number = 1; number <= 5; number++)
        {
            var donor = new Donor { TenantId = tenant, Name = $"Hak sahibi {number}", Code = $"HOLDER-{number}", MemberId = number == 1 ? holder.Id : null };
            var order = new CampaignOrder { TenantId = tenant, DonorId = donor.Id, OperationId = source.OperationId, Status = CampaignOrderStatus.Settled, TotalAmount = 100 };
            if (number == 5) { order.Status = CampaignOrderStatus.Open; unpaidOrder = order; }
            var line = new CampaignOrderLine { TenantId = tenant, OrderId = order.Id, OperationId = source.OperationId, ProductId = product.Id,
                PriceId = price.Id, ProductTitle = product.Title, Quantity = 1, UnitAmount = 100, LineTotal = 100, RuleCapacitySnapshot = 7, SpeciesRuleId = rule.Id };
            var proxy = new ProxyAuthorization { TenantId = tenant, OrderId = order.Id, EvidenceId = source.EvidenceId, GrantedAtUtc = now, Status = ProxyAuthorizationStatus.Verified };
            var share = new CampaignShare { TenantId = tenant, OrderId = order.Id, OrderLineId = line.Id, UnitNumber = 1, ActiveProxyId = proxy.Id, Status = CampaignShareStatus.Eligible };
            db.AddRange(donor, order, line, proxy, share, new CapacityReservation { TenantId = tenant, OrderId = order.Id, OrderLineId = line.Id,
                ProductId = product.Id, OperationId = source.OperationId, CommandId = Guid.NewGuid(), Units = 1, RequestedTtlMinutes = 30, Status = CapacityReservationStatus.Converted });
            expected.Add(share.Id);
        }
        await db.SaveChangesAsync();
        actor.Set("Creator", null, creator.Id);
        var registry = new CampaignAnimalService(db, scope, actor);
        var plans = new CampaignAllocationService(db, registry, scope, actor);
        var plan = await plans.CreateAsync(new(Guid.NewGuid(), source.OperationId));
        var preview = await plans.GetAsync(plan);
        var draftMembers = preview.Items.Where(i => i.Product == "Ortak hisse").ToList();
        Assert.Equal(5, draftMembers.Count);
        Assert.Single(draftMembers.Select(i => i.DraftGroupNumber).Distinct());
        Assert.All(draftMembers, item => Assert.Null(item.AnimalTag));
        Assert.Single(draftMembers, item => item.Issue == "SHARE_INELIGIBLE");
        Assert.Equal(4, draftMembers.Count(item => item.Issue == "GROUP_PENDING"));
        db.Add(animal);
        for (var number = 1; number <= 7; number++)
            db.Add(new CampaignAnimalSlot { TenantId = tenant, AnimalId = animal.Id, Number = number });
        unpaidOrder!.Status = CampaignOrderStatus.Settled;
        await db.SaveChangesAsync();
        await plans.AssignAnimalsAsync(plan, preview.Summary.Plan.Revision);
        preview = await plans.GetAsync(plan);
        Assert.Equal(draftMembers.Select(i => i.Id).Order(), preview.Items.Where(i => i.AnimalTag == animal.Tag).Select(i => i.Id).Order());
        Assert.Equal(5, preview.Items.Count(i => i.AnimalTag == animal.Tag));
        Assert.Equal(5, preview.Items.Where(i => i.AnimalTag == animal.Tag).Select(i => i.Donor).Distinct().Count());
        actor.Set("Reviewer", null, reviewer.Id);
        await plans.TransitionAsync(plan, preview.Summary.Plan.Revision, AllocationPlanStatus.Approved);
        var rev = (await plans.GetAsync(plan)).Summary.Plan.Revision;
        await plans.TransitionAsync(plan, rev, AllocationPlanStatus.Committed);
        await plans.TransitionAsync(plan, rev, AllocationPlanStatus.Committed);
        var task = await db.Set<OperationFieldTask>().SingleAsync(t => t.TenantId == tenant && t.PlanId == plan);
        var staff = new FieldStaffService(db, registry, scope, actor, new Microsoft.AspNetCore.DataProtection.EphemeralDataProtectionProvider());
        var tasks = new FieldTaskService(db, registry, staff);
        await tasks.ManageAsync(task.Id, new(Guid.NewGuid(), task.Revision, FieldTaskState.Assigned, GrantId: grant.Id));
        var field = Assert.Single(await tasks.MineAsync(tenant, 101), t => t.Id == task.Id);
        Assert.Equal(animal.Tag, field.Group?.Name);
        Assert.Equal(5, field.Shares!.Count);
        foreach (var state in new[] { FieldTaskState.Accepted, FieldTaskState.Started, FieldTaskState.Submitted })
            await tasks.RecordAsync(tenant, 101, task.Id, new(Guid.NewGuid(), task.Revision, state), default);
        actor.Set("Creator", null, creator.Id);
        await tasks.ManageAsync(task.Id, new(Guid.NewGuid(), task.Revision, FieldTaskState.Approved, EvidenceId: source.EvidenceId));
        var media = new FieldMediaService(db, staff, registry, scope, actor);
        var asset = new FieldMedia { TenantId = tenant, TaskId = task.Id, GrantId = grant.Id, Mime = "image/jpeg", State = FieldMediaState.Review };
        db.Add(asset);
        await db.SaveChangesAsync();
        var privacy = new FieldMediaReview(asset.Revision, source.EvidenceId, FieldMediaState.PrivacyApproved);
        await Assert.ThrowsAsync<InvalidOperationException>(() => media.DecideAsync(asset.Id, privacy));
        var jpeg = Convert.FromBase64String("/9j/4AAQSkZJRgABAgAAAQABAAD//gAPTGF2YzYzLjEuMTAyAP/bAEMACAQEBAQEBQUFBQUFBgYGBgYGBgYGBgYGBgcHBwgICAcHBwYGBwcICAgICQkJCAgICAkJCgoKDAwLCw4ODhERFP/EAEsAAQEAAAAAAAAAAAAAAAAAAAAHAQEAAAAAAAAAAAAAAAAAAAAAEAEAAAAAAAAAAAAAAAAAAAAAEQEAAAAAAAAAAAAAAAAAAAAA/8AAEQgACAAIAwEiAAIRAAMRAP/aAAwDAQACEQMRAD8Av4AP/9k=");
        var file = new FieldMediaFile { TenantId = tenant, MediaId = asset.Id, Mime = asset.Mime, Bytes = jpeg,
            Hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(jpeg)) };
        db.Add(file);
        await db.SaveChangesAsync();
        await media.DecideAsync(asset.Id, privacy);
        var publish = new FieldMediaReview((await db.Set<FieldMedia>().AsNoTracking().SingleAsync(m => m.Id == asset.Id)).Revision,
            source.EvidenceId, FieldMediaState.Published);
        await Assert.ThrowsAsync<InvalidOperationException>(() => media.DecideAsync(asset.Id, publish));
        actor.Set("Reviewer", null, reviewer.Id);
        await media.DecideAsync(asset.Id, publish);
        await media.DecideAsync(asset.Id, publish);
        Assert.Equal(5, (await media.RecipientsAsync(asset.Id)).Count);
        Assert.True(expected.SetEquals(await db.Set<FieldMediaShare>().Where(l => l.TenantId == tenant && l.MediaId == asset.Id).Select(l => l.ShareId).ToListAsync()));
        var portal = new DonorActivityService(db);
        var principal = QurbaniDistributionTests.Principal(login);
        Assert.Equal(asset.Id, Assert.Single(Assert.Single((await portal.ReadAsync(principal, null)).Shares).Media));
        Assert.Equal(jpeg, (await portal.ReadMediaAsync(principal, null, asset.Id, default)).Bytes);
        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            portal.ReadMediaAsync(QurbaniDistributionTests.Principal(outsider), null, asset.Id, default));
        var current = await db.Set<FieldMedia>().AsNoTracking().SingleAsync(m => m.Id == asset.Id);
        await media.DecideAsync(asset.Id, new(current.Revision, source.EvidenceId, FieldMediaState.Withdrawn));
        await Assert.ThrowsAsync<KeyNotFoundException>(() => portal.ReadMediaAsync(principal, null, asset.Id, default));
        Assert.Empty(Assert.Single((await portal.ReadAsync(principal, null)).Shares).Media);
        Assert.Equal(3, (await media.DecisionsAsync(asset.Id)).Count);
    }

    private static async Task VerifyFieldGroupAsync(DernekDbContext db, TenantContext scope, CurrentUserContext actor, Guid tenantId)
    {
        var animal = await db.CampaignAnimals.SingleAsync(x => x.TenantId == tenantId && x.Tag == "TEST-1");
        var reviewer = await db.Set<AppUser>().SingleAsync(x => x.TenantId == tenantId && x.Code == "RULE-CREATOR");
        var group = new CampaignAnimalGroup { TenantId = tenantId, OperationId = animal.OperationId, SiteId = animal.SiteId,
            Name = "Test grubu", CreatedBy = animal.CreatedBy, ApprovedBy = reviewer.Id, ApprovedAtUtc = DateTime.UtcNow };
        var member = new CampaignGroupMember { TenantId = tenantId, OperationId = animal.OperationId, SiteId = animal.SiteId,
            AnimalId = animal.Id, GroupId = group.Id, Active = true };
        var team = new OrganizationTeam { TenantId = tenantId, Name = "Test saha ekibi" };
        var employee = new HrStaff { TenantId = tenantId, TeamId = team.Id, FullName = "Test personeli" };
        var fieldTeam = new OperationFieldTeam { TenantId = tenantId, OrganizationTeamId = team.Id, OperationId = animal.OperationId,
            SiteId = animal.SiteId, Capacity = 1, CreatedBy = reviewer.Id };
        var grant = new FieldStaffGrant { TenantId = tenantId, ExpectedTelegramId = 101, FieldTeamId = fieldTeam.Id,
            OperationId = animal.OperationId, SiteId = animal.SiteId, StaffId = employee.Id, IssuedBy = reviewer.Id,
            EvidenceId = animal.EvidenceId, VerifiedAtUtc = DateTime.UtcNow, ExpiresAtUtc = DateTime.UtcNow.AddDays(1) };
        var plan = new CampaignAllocationPlan { TenantId = tenantId, OperationId = animal.OperationId, CreatedBy = reviewer.Id };
        var task = new OperationFieldTask { TenantId = tenantId, OperationId = animal.OperationId, SiteId = animal.SiteId,
            AnimalId = animal.Id, PlanId = plan.Id, GrantId = grant.Id, CreatedBy = reviewer.Id, DueUtc = DateTime.UtcNow,
            State = FieldTaskState.Assigned, Title = "Atanmış görev" };
        db.AddRange(group, member, team, employee, fieldTeam, grant, plan, task);
        await db.SaveChangesAsync();
        var registry = new CampaignAnimalService(db, scope, actor);
        var staff = new FieldStaffService(db, registry, scope, actor, new Microsoft.AspNetCore.DataProtection.EphemeralDataProtectionProvider());
        var service = new FieldTaskService(db, registry, staff);
        var assigned = Assert.Single(await service.MineAsync(tenantId, 101));
        Assert.Equal(task.Id, assigned.Id);
        Assert.Equal(new WorkerGroup(group.Id, group.Name), assigned.Group);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.MineAsync(tenantId, 102));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.MineAsync(Guid.NewGuid(), 101));
        var allocations = new CampaignAllocationService(db, registry, scope, actor);
        var slot = new CampaignAnimalSlot { TenantId = tenantId, AnimalId = animal.Id, Number = 1 };
        var unit = await db.CampaignShares.FirstAsync(x => x.TenantId == tenantId && x.Order.OperationId == animal.OperationId);
        var item = new CampaignAllocationItem { TenantId = tenantId, OperationId = animal.OperationId, PlanId = plan.Id,
            ShareId = unit.Id, ShareRevision = unit.Revision, SlotId = slot.Id, AnimalRevision = animal.Revision };
        db.AddRange(slot, item);
        await db.SaveChangesAsync();
        Assert.Equal(group.Name, Assert.Single((await allocations.GetAsync(plan.Id)).Items).GroupName);
        var roster = await allocations.RosterAsync(animal.OperationId);
        Assert.Null(Assert.Single(roster, r => r.Id == unit.Id).Animal);
        item.Committed = true;
        await db.SaveChangesAsync();
        Assert.Null(Assert.Single(await allocations.RosterAsync(animal.OperationId), r => r.Id == unit.Id).Animal);
        plan.Status = AllocationPlanStatus.Committed;
        await db.SaveChangesAsync();
        var assignedShare = Assert.Single(await allocations.RosterAsync(animal.OperationId), r => r.Id == unit.Id);
        Assert.Equal(animal.Tag, assignedShare.Animal);
        Assert.Equal(group.Name, assignedShare.GroupName);
        Assert.Equal(1, assignedShare.Position);
        Assert.False(assignedShare.FieldApproved);
        var labels = new OperationLabelService(db, registry, scope, actor, new Microsoft.AspNetCore.DataProtection.EphemeralDataProtectionProvider());
        var personal = await labels.IssueAsync(new(Guid.NewGuid(), animal.OperationId, null, null, unit.Revision, ShareId: unit.Id));
        var scan = new LabelScan((await labels.PrintAsync(personal)).Value);
        Assert.Equal(unit.Id, (await service.ResolveAssignedAsync(tenantId, 101, scan, default)).ShareId);
        await Assert.ThrowsAsync<KeyNotFoundException>(() => service.ResolveAssignedAsync(tenantId, 102, scan, default));
        member.Active = false;
        await db.SaveChangesAsync();
        Assert.Null(Assert.Single(await service.MineAsync(tenantId, 101)).Group);
        var project = new ProjectEvent { TenantId = tenantId, Title = "Test kuyusu" };
        var well = new WaterProject { TenantId = tenantId, OperationId = animal.OperationId, SiteId = animal.SiteId,
            ProjectEventId = project.Id, Target = 100, CreatedBy = reviewer.Id };
        var stage = new WaterStage { TenantId = tenantId, OperationId = animal.OperationId, SiteId = animal.SiteId,
            WaterProjectId = well.Id, Title = "Teslim belgesi", Weight = 100, DueUtc = DateTime.UtcNow, CreatedBy = reviewer.Id };
        var stageTask = new OperationFieldTask { TenantId = tenantId, OperationId = animal.OperationId, SiteId = animal.SiteId,
            WaterStageId = stage.Id, GrantId = grant.Id, CreatedBy = reviewer.Id, DueUtc = DateTime.UtcNow,
            State = FieldTaskState.Assigned, Title = stage.Title };
        db.AddRange(project, well, stage, stageTask);
        await db.SaveChangesAsync();
        var wellLabel = await labels.IssueAsync(new(Guid.NewGuid(), well.OperationId, null, null, well.Revision, WaterProjectId: well.Id));
        var wellScan = new LabelScan((await labels.PrintAsync(wellLabel)).Value);
        Assert.Equal(project.Title, (await service.ResolveAssignedAsync(tenantId, 101, wellScan, default)).Name);
        Assert.Equal(well.Id, (await labels.ResolveAsync(wellScan)).WaterProjectId);
        Assert.Empty(await new WaterProjectService(db, registry, scope, actor).ContributorsAsync(well.Id));
        await Assert.ThrowsAsync<KeyNotFoundException>(() => service.ResolveAssignedAsync(tenantId, 102, wellScan, default));
        var waterTask = Assert.Single(await service.MineAsync(tenantId, 101), t => t.Id == stageTask.Id);
        Assert.Equal(new WorkerGroup(well.Id, project.Title), waterTask.Group);
        var media = new FieldMediaService(db, staff, registry, scope, actor);
        byte[] part = [0, 0, 0, 16, 102, 116, 121, 112, 105, 115, 111, 109, 0, 0, 0, 0];
        var hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(part));
        await using var peerDb = new DernekDbContext(new DbContextOptionsBuilder<DernekDbContext>()
            .UseNpgsql(Environment.GetEnvironmentVariable("DERNEK_TEST_POSTGRESQL")!).Options, scope);
        var peerRegistry = new CampaignAnimalService(peerDb, scope, actor);
        var peerStaff = new FieldStaffService(peerDb, peerRegistry, scope, actor, new Microsoft.AspNetCore.DataProtection.EphemeralDataProtectionProvider());
        var peer = new FieldMediaService(peerDb, peerStaff, peerRegistry, scope, actor);
        foreach (var target in new[] { assigned, waterTask })
        {
            var upload = new FieldMediaInput(Guid.NewGuid(), target.Id, "video/mp4", part.Length, hash);
            var ids = await Task.WhenAll(media.BeginAsync(tenantId, 101, upload, default), peer.BeginAsync(tenantId, 101, upload, default));
            var mediaId = Assert.Single(ids.Distinct());
            Assert.Equal(mediaId, await media.BeginAsync(tenantId, 101, upload, default));
            await Assert.ThrowsAsync<KeyNotFoundException>(() => media.PartAsync(tenantId, 102, mediaId, 0, part, default));
            await Task.WhenAll(media.PartAsync(tenantId, 101, mediaId, 0, part, default), peer.PartAsync(tenantId, 101, mediaId, 0, part, default));
            await media.PartAsync(tenantId, 101, mediaId, 0, part, default);
            await Assert.ThrowsAsync<InvalidOperationException>(() => media.PartAsync(tenantId, 101, mediaId, 0, new byte[part.Length], default));
            Assert.Single((await media.StatusAsync(tenantId, 101, mediaId, default)).Parts);
            await Task.WhenAll(media.CompleteAsync(tenantId, 101, mediaId, default), peer.CompleteAsync(tenantId, 101, mediaId, default));
            Assert.Equal(FieldMediaState.Queued, (await media.StatusAsync(tenantId, 101, mediaId, default)).State);
            Assert.Equal(target.Id, (await db.Set<FieldMedia>().SingleAsync(m => m.Id == mediaId)).TaskId);
        }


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
