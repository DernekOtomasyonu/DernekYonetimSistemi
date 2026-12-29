using System.Security.Claims;
using Dernek.Business.Dtos;
using Dernek.Business.Services;
using Dernek.Common.Constants;
using Dernek.Common.Enums;
using Dernek.Common.Logic;
using Dernek.Data.Persistence;
using Dernek.Data.Tenancy;
using Dernek.Domain.Entities;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Dernek.Tests;

public sealed class QurbaniDistributionTests
{
    [Fact]
    public void ShareAmountsPreserveEveryCentAfterRegrouping()
    {
        var split = new QurbaniSplit(100m, 3);
        Assert.Equal(33.34m, split.AmountFor(1));
        Assert.Equal(33.33m, split.AmountFor(2));
        Assert.Equal("₺33,34", ErpLogic.FormatMoney(split.AmountFor(1), CurrencyCode.TRY));
        Assert.Throws<ArgumentOutOfRangeException>(() => split.AmountFor(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => split.AmountFor(4));
        foreach (var total in new[] { 0.01m, 19.99m, 12500.04m, 9999999999999999.99m })
        foreach (var count in new[] { 1, 2, 3, 7, 11, 5000 })
        {
            var shares = new QurbaniSplit(total, count);
            var groups = Enumerable.Range(1, count).GroupBy(n => n % 7);
            Assert.Equal(total, groups.Sum(g => g.Sum(shares.AmountFor)));
        }
    }

    public enum MovementCase
    {
        Valid, DuplicatePending, DifferentMember, DifferentAccount, DifferentAccountId,
        MissingEvidence, DifferentReference, OtherTenant, ForeignAccount, DifferentChannel
    }

    [Theory]
    [InlineData(MovementCase.Valid)]
    [InlineData(MovementCase.DuplicatePending)]
    [InlineData(MovementCase.DifferentMember)]
    [InlineData(MovementCase.DifferentAccount)]
    [InlineData(MovementCase.DifferentAccountId)]
    [InlineData(MovementCase.MissingEvidence)]
    [InlineData(MovementCase.DifferentReference)]
    [InlineData(MovementCase.OtherTenant)]
    [InlineData(MovementCase.ForeignAccount)]
    [InlineData(MovementCase.DifferentChannel)]
    public async Task DirectReceiptsToFieldPlanAndPrivatePortal(MovementCase scenario)
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<DernekDbContext>().UseSqlite(connection).Options;
        await using var setup = new DernekDbContext(options, new TenantContext());
        await setup.Database.EnsureCreatedAsync();
        await RunAsync(options, scenario);
    }

    [Fact]
    public async Task AmbiguousReceiptsAreHeldForReviewWithoutMergingOrCountingThem()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<DernekDbContext>().UseSqlite(connection).Options;
        await using var setup = new DernekDbContext(options, new TenantContext());
        await setup.Database.EnsureCreatedAsync();
        await ReviewAsync(options);
    }

    internal static async Task ReviewAsync(DbContextOptions<DernekDbContext> options)
    {
        var scope = new TenantContext();
        var actor = new CurrentUserContext();
        await using var db = new DernekDbContext(options, scope);
        var tenant = new Tenant { Code = "REVIEW", Slug = "review" };
        var peer = new Tenant { Code = "REVIEW2", Slug = "review2" };
        var id = tenant.Id;
        var admin = new AppUser { TenantId = id, Role = UserRole.TenantAdmin, Code = "ADM", Email = "admin@review.invalid" };
        var member = new Member { TenantId = id, Code = "M1", FullName = "Owner", AnnualDuesAmount = 410.25m };
        var owner = new AppUser { TenantId = id, Role = UserRole.Member, MemberId = member.Id, Code = "MEM", Email = "owner@review.invalid" };
        var donor = new Donor { TenantId = id, Code = "D1", Name = "Owner", MemberId = member.Id };
        QurbaniRecord Record(string code, string certificate) => new()
        {
            TenantId = id, MemberId = member.Id, Code = code, CertificateNo = certificate, Shares = 1, AmountTry = 100,
            Country = "TR", Region = "Ankara", SlaughterDate = DateTime.UtcNow, SlaughterStatus = SlaughterStatus.Planned
        };
        Donation Receipt(QurbaniRecord record, string code, decimal amount = 100, DonationStatus state = DonationStatus.PendingReconciliation) =>
            new() { TenantId = id, MemberId = member.Id, DonorId = donor.Id, QurbaniRecordId = record.Id, Code = code,
                ReceiptNo = code, Amount = amount, Date = DateTime.UtcNow.Date, Status = state };
        var a = Record("Q1", "KRB-1");
        var b = Record("Q2", " krb-1 ");
        var duplicate = Record("Q3", "KRB-3");
        var mismatch = Record("Q4", "KRB-4");
        var corrected = Record("Q5", "KRB-5");
        var cancelled = Record("Q6", "KRB-6");
        var noAmount = Record("Q7", "KRB-7");
        noAmount.AmountTry = 0;
        var tooSmall = Record("Q8", "KRB-8");
        tooSmall.AmountTry = 0.01m;
        tooSmall.Shares = 2;
        var differentDonor = new Donor { TenantId = id, Code = "D2", Name = "Different" };
        var wrongOwner = Record("Q9", "KRB-9");
        var wronglyLinked = Receipt(wrongOwner, "R9");
        wronglyLinked.DonorId = differentDonor.Id;
        db.AddRange(tooSmall, differentDonor, wrongOwner, wronglyLinked);
        var otherTenant = new QurbaniRecord { TenantId = peer.Id, Code = "Q-PEER", CertificateNo = "KRB-5", Shares = 1, AmountTry = 10 };
        var wrongAmount = Receipt(mismatch, "R4", 99);
        db.AddRange(tenant, peer, admin, member, owner, donor, a, b, duplicate, mismatch, corrected, cancelled, noAmount, otherTenant,
            Receipt(a, "R1"), Receipt(b, "R2"), Receipt(duplicate, "R3-A"), Receipt(duplicate, "R3-B"),
            wrongAmount, Receipt(corrected, "R5-A", state: DonationStatus.Cancelled), Receipt(corrected, "R5-B"),
            Receipt(cancelled, "R6", state: DonationStatus.Cancelled));
        await db.SaveChangesAsync();
        scope.Set(id, null, null);
        actor.Set("Admin", null, admin.Id);
        var finance = new FinanceService(db, scope, actor);
        var aid = new AidService(db, scope, actor, finance);
        var view = await aid.QurbaniGroupsAsync();
        Assert.Equal(8, view.Conflicts.Count);
        Assert.Contains("toplam tutar", view.Conflicts[tooSmall.Id]);
        Assert.Contains("bağışçı", view.Conflicts[wrongOwner.Id]);
        Assert.Contains("toplam tutar", view.Conflicts[noAmount.Id]);
        Assert.Contains("Belge numarası", view.Conflicts[a.Id]);
        Assert.Equal(view.Conflicts[a.Id], view.Conflicts[b.Id]);
        Assert.Contains("birden fazla etkin", view.Conflicts[duplicate.Id]);
        Assert.Contains("tutar", view.Conflicts[mismatch.Id]);
        Assert.Equal(corrected.Id, Assert.Single(view.Pending).Record.Id);
        Assert.Equal("R5-B", Assert.Single(view.Donations).Value.ReceiptNo);
        Assert.Equal(1m, (await finance.GetDashboardAsync()).QurbaniShares);
        foreach (var key in view.Conflicts.Keys)
            await Assert.ThrowsAsync<InvalidOperationException>(() => aid.SaveQurbaniGroupAsync(
                new(Guid.NewGuid(), null, "Held", CampaignSpeciesKind.LargeLivestock, new Dictionary<Guid,int> { [key] = 1 })));
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            finance.ConfirmDonationAsync(wrongAmount.Id, Guid.NewGuid().ToString(), "REVIEW"));
        Assert.Contains("inceleme", error.Message);
        var activity = await new DonorActivityService(db).ReadAsync(Principal(owner), null);
        Assert.Equal("KRB-5", Assert.Single(activity.Direct).Certificate);
        Assert.Equal(9, await db.Donations.CountAsync(x => x.TenantId == id));
        Assert.Empty(await db.Set<QurbaniShareGroup>().ToListAsync());
        var ownerUser = new CurrentUserContext();
        ownerUser.Set("Member", null, owner.Id);
        var records = new MemberPortalService(db, scope, ownerUser);
        Assert.Empty(await records.MyUnlinkedQurbaniAsync(member.Id));
        Assert.DoesNotContain(await records.MyDonationsAsync(member.Id), d => d.ReceiptNo == wronglyLinked.ReceiptNo);
        if (db.Database.IsNpgsql())
        {
            async Task<Guid?> RequestDuesAsync()
            {
                await using var session = new DernekDbContext(options, scope);
                return await new MemberService(session, scope, ownerUser).CollectDuesAsync(member.Id);
            }
            var requests = await Task.WhenAll(RequestDuesAsync(), RequestDuesAsync(), RequestDuesAsync());
            Assert.NotNull(Assert.Single(requests.Distinct()));
            Assert.Equal(1, await db.CashflowEntries.CountAsync(c => c.TenantId == id && c.MemberId == member.Id));
        }
    }

    internal static ClaimsPrincipal Principal(AppUser user) => new(new ClaimsIdentity([
        new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()), new Claim(ClaimTypes.Role, AppRoles.Member),
        new Claim(AppClaims.TenantId, user.TenantId!.Value.ToString())], "Test"));

    internal static async Task<(Guid Operation, Guid Product, Guid Price, Guid Site, Guid Rule)> OpenCampaignAsync(
        DernekDbContext db, TenantContext scope, CurrentUserContext actor, Guid maker, Guid reviewer, Guid evidence,
        string place, string title, DateTime now)
    {
        var catalog = new CampaignCatalogService(db, scope, actor);
        var operations = new CampaignOperationService(db, scope, actor);
        var finance = new FinanceService(db, scope, actor);
        actor.Set("Maker", null, maker);
        var rule = await catalog.CreateRuleAsync(new(Guid.NewGuid(), CampaignSpeciesKind.LargeLivestock, 7, evidence));
        actor.Set("Reviewer", null, reviewer);
        await catalog.ReviewRuleAsync(rule, new((await catalog.ListAsync()).Rules.Single(x => x.Id == rule).Revision, evidence));
        actor.Set("Maker", null, maker);
        var region = await catalog.CreateRegionAsync(new(Guid.NewGuid(), "TR", place, null, "Europe/Istanbul"));
        var site = await catalog.CreateSiteAsync(new(Guid.NewGuid(), region, null, "Test site", "Europe/Istanbul"));
        var operation = await operations.CreateAsync(new(Guid.NewGuid(), null, title, CampaignAidKind.Qurbani,
            now.Date, now.Date.AddDays(10), "TR", null, 1000, 7, RegionId: region));
        var product = await catalog.CreateProductAsync(new(Guid.NewGuid(), operation, "Large", CampaignProductKind.FixedContribution, 7, rule));
        var price = await catalog.CreatePriceAsync(new(Guid.NewGuid(), product, CurrencyCode.TRY, 100, now.Date, now.Date.AddDays(5)));
        var campaign = (await operations.ListAsync()).Single(x => x.Id == operation).CampaignId;
        await finance.SetCampaignPermitAsync(campaign, false, "", null, null, evidence);
        actor.Set("Reviewer", null, reviewer);
        await catalog.PublishPriceAsync(price, (await catalog.ListAsync()).Prices.Single(x => x.Id == price).Revision, evidenceId: evidence);
        await operations.ApproveAsync(operation, new((await operations.ListAsync()).Single(x => x.Id == operation).Revision, evidence));

        actor.Set("Maker", null, maker);
        return (operation, product, price, site, rule);
    }

    private static async Task ChangeMovementAsync(DbContextOptions<DernekDbContext> options, TenantContext scope,
        Guid donationId, MovementCase scenario)
    {
        // Önizleme açıkken başka bir oturumun kaydettiği eski veya tutarsız veriyi canlandır.
        await using var writer = new DernekDbContext(options, scope);
        var cash = await writer.CashflowEntries.SingleAsync(c => c.TenantId == scope.TenantId && c.DonationId == donationId);
        var peer = new Tenant { Code = $"PEER-{(int)scenario}", Slug = $"peer-{(int)scenario}" };
        switch (scenario)
        {
            case MovementCase.DifferentChannel:
                (await writer.Donations.SingleAsync(d => d.TenantId == cash.TenantId && d.Id == donationId)).Channel = DonationChannel.BankTransfer;
                break;
            case MovementCase.DuplicatePending:
            case MovementCase.OtherTenant:
                if (scenario == MovementCase.OtherTenant) writer.Add(peer);
                writer.Add(new CashflowEntry
                {
                    TenantId = scenario == MovementCase.OtherTenant ? peer.Id : cash.TenantId,
                    DonationId = donationId, Code = "SECOND", Amount = cash.Amount, Date = cash.Date,
                    Category = CashflowCategory.DonationIncome, Direction = FlowDirection.In, Status = MovementStatus.Pending
                });
                break;
            case MovementCase.DifferentMember:
                var member = new Member { TenantId = cash.TenantId, Code = "M2", FullName = "Other" };
                writer.Add(member);
                cash.MemberId = member.Id;
                break;
            case MovementCase.DifferentAccount:
                cash.PaymentAccount = Guid.NewGuid().ToString();
                break;
            case MovementCase.DifferentAccountId:
                var other = new FinanceAccount { TenantId = cash.TenantId, Code = "OTHER", Name = "Other" };
                writer.Add(other);
                cash.FinanceAccountId = other.Id;
                break;
            case MovementCase.ForeignAccount:
                var foreign = new FinanceAccount { TenantId = peer.Id, Code = "OTHER", Name = "Other" };
                writer.AddRange(peer, foreign);
                var donation = await writer.Donations.SingleAsync(d => d.TenantId == cash.TenantId && d.Id == donationId);
                cash.FinanceAccountId = foreign.Id;
                donation.PaymentAccount = cash.PaymentAccount = foreign.Id.ToString();
                break;
            case MovementCase.MissingEvidence:
                cash.PaymentEvidenceDocumentId = null;
                break;
            case MovementCase.DifferentReference:
                cash.PaymentReference = "OTHER";
                break;
            default: throw new ArgumentOutOfRangeException(nameof(scenario));
        }
        await writer.SaveChangesAsync();
    }

    internal static async Task RunAsync(DbContextOptions<DernekDbContext> options, MovementCase scenario)
    {
        var scope = new TenantContext();
        var actor = new CurrentUserContext();
        await using var db = new DernekDbContext(options, scope);
        var tenant = new Tenant { Code = $"SPLIT-{(int)scenario}", Slug = $"split-{(int)scenario}" };
        var id = tenant.Id;
        var maker = new AppUser { TenantId = id, Code = "ADM1", Role = UserRole.TenantAdmin, Email = "admin1@split.invalid" };
        var reviewer = new AppUser { TenantId = id, Code = "ADM2", Role = UserRole.TenantAdmin, Email = "admin2@split.invalid" };
        var member = new Member { TenantId = id, Code = "M1", FullName = "Owner" };
        var login = new AppUser { TenantId = id, Code = "USER", Role = UserRole.Member, MemberId = member.Id, Email = "member@split.invalid" };
        var first = new Donor { TenantId = id, Code = "D1", Name = "Owner", MemberId = member.Id };
        var second = new Donor { TenantId = id, Code = "D2", Name = "Peer" };
        var evidence = new EvidenceDocument { TenantId = id, Code = "PROOF", Title = "Test evidence" };
        var account = new FinanceAccount { TenantId = id, Currency = CurrencyCode.TRY, Name = "Split account", Kind = FinanceAccountKind.Cash };
        db.AddRange(tenant, maker, reviewer, member, login, first, second, evidence, account);
        await db.SaveChangesAsync();
        scope.Set(id, null, null);
        actor.Set("Maker", null, maker.Id);
        var operations = new CampaignOperationService(db, scope, actor);
        var finance = new FinanceService(db, scope, actor);
        var aid = new AidService(db, scope, actor, finance);
        var orders = new CampaignOrderService(db, scope, actor, finance);
        var reservations = new ShareReservationService(db, scope, actor);
        var registry = new CampaignAnimalService(db, scope, actor);
        var links = new QurbaniFieldService(db, scope, actor, aid, registry, orders, reservations);
        var plans = new CampaignAllocationService(db, registry, scope, actor);
        var portal = new DonorActivityService(db);
        var owner = Principal(login);
        var now = DateTime.UtcNow;
        var (operation, product, price, site, rule) = await OpenCampaignAsync(db, scope, actor, maker.Id, reviewer.Id,
            evidence.Id, "Ankara", "Field test", now);
        var request = new NewQurbaniDto("", "", QurbaniPeriod.EidAlAdha, QurbaniType.Obligatory,
            "Türkiye", "Ankara", 2, 200, first.Id, DonationChannel.Cash, Guid.NewGuid());
        var a = await aid.AddQurbaniAsync(request);
        Assert.Equal(a, await aid.AddQurbaniAsync(request));
        var b = await aid.AddQurbaniAsync(request with { Shares = 1, AmountTry = 100, DonorId = second.Id, CommandId = Guid.NewGuid() });
        var group = new QurbaniGroupInput(Guid.NewGuid(), null, "Private peer label", CampaignSpeciesKind.LargeLivestock,
            new Dictionary<Guid, int> { [a] = 1, [b] = 1 });
        await aid.SaveQurbaniGroupAsync(group);
        await Assert.ThrowsAsync<InvalidOperationException>(() => links.PreviewAsync(a));
        var view = await aid.QurbaniGroupsAsync();
        Assert.Equal(100m, Assert.Single(view.Pending).AvailableTry);
        await aid.SaveQurbaniGroupAsync(group with { Id = Guid.NewGuid(), Name = "Second group", Shares = new Dictionary<Guid, int> { [a] = 1 } });
        await Assert.ThrowsAsync<InvalidOperationException>(() => links.PreviewAsync(a));
        var before = await portal.ReadAsync(owner, null);
        var direct = Assert.Single(before.Direct);
        Assert.Equal(2, direct.Groups.Count);
        Assert.Equal(new[] { 1, 2 }, direct.Groups.SelectMany(g => g.Numbers));
        Assert.Equal(200m, direct.Groups.Sum(g => g.Amount));
        Assert.DoesNotContain("Private peer label", System.Text.Json.JsonSerializer.Serialize(before));
        Assert.DoesNotContain("Peer", System.Text.Json.JsonSerializer.Serialize(before));
        Assert.Empty(before.Orders);

        actor.Set("Reviewer", null, reviewer.Id);
        foreach (var donation in view.Donations.Values)
            await finance.ConfirmDonationAsync(donation.Id, account.Id.ToString(), $"PAY-{donation.Id:N}",
                paymentEvidenceId: evidence.Id, sourceCountry: "TR", paymentDate: now.Date);
        actor.Set("Maker", null, maker.Id);
        var beforeLink = await finance.GetDashboardAsync();
        Assert.Equal(3m, beforeLink.QurbaniShares);
        Assert.Equal(300m, beforeLink.CashInTry);
        var preview = await links.PreviewAsync(a);
        Assert.Equal(2, preview.Sources.Count);
        Assert.Equal(2, preview.GroupNames.Count);
        Assert.Equal(price, Assert.Single(preview.Offers).PriceId);
        var command = new QurbaniFieldInput(Guid.NewGuid(), a, price, preview.GroupRevisions.ToArray(),
            preview.Sources.Select(s => s.DonationId).ToArray());
        if (scenario != MovementCase.Valid)
        {
            await ChangeMovementAsync(options, scope, view.Donations[a].Id, scenario);
            var current = await aid.QurbaniGroupsAsync();
            if (scenario == MovementCase.OtherTenant)
            {
                Assert.Empty(current.Conflicts);
                Assert.Equal(2, (await links.PreviewAsync(a)).Sources.Count);
                Assert.Equal(command.CommandId, await links.LinkAsync(command));
                Assert.Equal(2, await db.CampaignOrders.CountAsync());
                return;
            }

            // Sağlam belgeden başlansa bile bağlı grubun tamamı bekler.
            await Assert.ThrowsAsync<InvalidOperationException>(() => links.PreviewAsync(b));
            await Assert.ThrowsAsync<InvalidOperationException>(() => links.LinkAsync(command));
            Assert.Equal(a, Assert.Single(current.Conflicts).Key);
            Assert.DoesNotContain(a, current.Donations.Keys);
            Assert.All(current.Groups, g => Assert.True(g.RequiresReview));
            Assert.Empty((await portal.ReadAsync(owner, null)).Direct);
            Assert.Equal(1m, (await finance.GetDashboardAsync()).QurbaniShares);
            Assert.False(await db.CampaignOrders.AnyAsync());
            Assert.False(await db.CampaignOrderPayments.AnyAsync());
            Assert.False(await db.CapacityReservations.AnyAsync());
            Assert.False(await db.CampaignShares.AnyAsync());
            Assert.Equal(0m, (await db.Campaigns.AsNoTracking().SingleAsync()).RaisedTry);
            Assert.Equal(2, await db.Donations.CountAsync());
            Assert.Equal(4, await db.LedgerEntries.CountAsync());
            return;
        }
        await Assert.ThrowsAsync<InvalidOperationException>(() => links.LinkAsync(command with { GroupRevisions = [] }));
        await Assert.ThrowsAsync<InvalidOperationException>(() => links.LinkAsync(command with { PriceId = Guid.NewGuid() }));
        actor.Set("Member", null, login.Id);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => links.LinkAsync(command));
        actor.Set("Maker", null, maker.Id);
        scope.Clear();
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => links.LinkAsync(command));
        scope.Set(id, null, null);
        var stock = await db.CampaignProducts.SingleAsync();
        stock.CapacityUnits = 2;
        await db.SaveChangesAsync();
        await Assert.ThrowsAsync<InvalidOperationException>(() => links.LinkAsync(command));
        Assert.Empty(await db.CampaignOrders.ToListAsync());
        Assert.Empty(await db.CampaignOrderPayments.ToListAsync());
        Assert.Equal(0, (await db.Campaigns.SingleAsync()).RaisedTry);
        stock = await db.CampaignProducts.SingleAsync();
        stock.CapacityUnits = 7;
        await db.SaveChangesAsync();
        if (db.Database.IsNpgsql())
        {
            async Task<Guid> LinkFromSessionAsync()
            {
                await using var session = new DernekDbContext(options, scope);
                var financeSession = new FinanceService(session, scope, actor);
                return await new QurbaniFieldService(session, scope, actor,
                    new AidService(session, scope, actor, financeSession), new CampaignAnimalService(session, scope, actor),
                    new CampaignOrderService(session, scope, actor, financeSession),
                    new ShareReservationService(session, scope, actor)).LinkAsync(command);
            }
            var submitted = await Task.WhenAll(LinkFromSessionAsync(), LinkFromSessionAsync());
            Assert.All(submitted, key => Assert.Equal(command.CommandId, key));
            db.ChangeTracker.Clear();
        }
        Assert.Equal(command.CommandId, await links.LinkAsync(command));
        Assert.Equal(command.CommandId, await links.LinkAsync(command));
        await Assert.ThrowsAsync<InvalidOperationException>(() => links.LinkAsync(command with { CommandId = Guid.NewGuid() }));
        await Assert.ThrowsAsync<InvalidOperationException>(() => links.LinkAsync(command with { GroupRevisions = [Guid.NewGuid()] }));
        await Assert.ThrowsAsync<InvalidOperationException>(() => links.LinkAsync(command with { DonationIds = [command.DonationIds[0]] }));
        Assert.Equal(2, await db.CampaignOrders.CountAsync());
        Assert.Equal(3, await db.CampaignShares.CountAsync());
        Assert.Equal(2, await db.CampaignOrderPayments.CountAsync());
        Assert.Equal(2, await db.Donations.CountAsync());
        Assert.Equal(2, await db.CashflowEntries.CountAsync());
        Assert.Equal(4, await db.LedgerEntries.CountAsync());
        Assert.Equal(300m, (await db.Campaigns.AsNoTracking().SingleAsync()).RaisedTry);
        Assert.Equal(300m, (await db.Donors.AsNoTracking().ToListAsync()).Sum(d => d.TotalDonatedTry));
        var after = await aid.QurbaniGroupsAsync();
        var afterLink = await finance.GetDashboardAsync();
        Assert.Equal(beforeLink.QurbaniShares, afterLink.QurbaniShares);
        Assert.Equal(beforeLink.NetTry, afterLink.NetTry);
        Assert.Equal(2, after.Orders[a].Shares.Count);
        Assert.Empty(after.Pending);
        Assert.All(after.Groups, g => Assert.True(g.LinkedToField));
        await Assert.ThrowsAsync<InvalidOperationException>(() => aid.DeleteQurbaniGroupAsync(group.Id, after.Groups.Single(g => g.Id == group.Id).Revision));
        var linked = await portal.ReadAsync(owner, null);
        Assert.Empty(linked.Direct);
        Assert.Equal(200m, Assert.Single(linked.Orders).Confirmed);
        Assert.Equal(2, linked.Shares.Count);
        Assert.All(linked.Shares, s => { Assert.False(s.VerifiedProxy); Assert.Null(s.AnimalTag); });
        Assert.DoesNotContain("Peer", System.Text.Json.JsonSerializer.Serialize(linked));

        var plan = await plans.CreateAsync(new(Guid.NewGuid(), operation));
        var draft = await plans.GetAsync(plan);
        Assert.Equal(3, draft.Summary.Issues);
        Assert.Equal(new[] { 1, 2 }, draft.Items.GroupBy(x => x.DraftGroupNumber).Select(g => g.Count()).Order());
        Assert.Equal(2, draft.Items.GroupBy(x => x.DraftGroupNumber).Single(g => g.Count() == 2).Select(s => s.Donor).Distinct().Count());
        await Assert.ThrowsAsync<InvalidOperationException>(() => plans.CreateAsync(new(Guid.NewGuid(), operation)));
        var proxies = new ProxyAuthorizationService(db, scope, actor);
        foreach (var order in after.Orders.Values)
        {
            actor.Set("Maker", null, maker.Id);
            var data = await proxies.ListAsync(order.OrderId);
            var proxy = await proxies.CreateAsync(order.OrderId, new(Guid.NewGuid(), data.OrderRevision, data.Units.Select(u => u.Id).ToList(),
                evidence.Id, "Test grantor", ProxyAuthorizationKind.Written, "Test coverage", now.Date, now.AddDays(3)));
            actor.Set("Reviewer", null, reviewer.Id);
            await proxies.ReviewAsync(order.OrderId, proxy, new((await proxies.ListAsync(order.OrderId)).Proxies.Single().Revision, evidence.Id, true, "Test review"));
        }
        foreach (var tag in new[] { "A-1", "A-2" })
        {
            var animal = new CampaignAnimal { TenantId = id, OperationId = operation, ProductId = product, SiteId = site, Tag = tag,
                SpeciesRuleId = rule, CreatedBy = maker.Id, ApprovedBy = reviewer.Id, ApprovedAtUtc = now, EvidenceId = evidence.Id,
                ReviewerMandateId = evidence.Id, ReviewEvidenceId = evidence.Id, CapacitySnapshot = 7 };
            db.Add(animal);
            for (int n = 1; n <= 7; n++) db.Add(new CampaignAnimalSlot { TenantId = id, AnimalId = animal.Id, Number = n });
        }
        await db.SaveChangesAsync();
        actor.Set("Maker", null, maker.Id);
        await plans.AssignAnimalsAsync(plan, draft.Summary.Plan.Revision);
        draft = await plans.GetAsync(plan);
        Assert.Equal(0, draft.Summary.Issues);
        Assert.Equal(2, draft.Items.Select(i => i.AnimalTag).Distinct().Count());
        Assert.All((await portal.ReadAsync(owner, null)).Shares, s => Assert.Null(s.AnimalSlot));
        await Assert.ThrowsAsync<InvalidOperationException>(() => plans.TransitionAsync(plan, draft.Summary.Plan.Revision, AllocationPlanStatus.Approved));
        // Bir vekâletin geri çekilmesi tüm ortak grubu beklemeye alır, diğer grubu taşımaz.
        actor.Set("Reviewer", null, reviewer.Id);
        var peerOrder = after.Orders[b].OrderId;
        var originalProxy = (await proxies.ListAsync(peerOrder)).Proxies.Single();
        await proxies.RevokeAsync(peerOrder, originalProxy.Id, new(originalProxy.Revision, "Test withdrawal", evidence.Id));
        await Assert.ThrowsAsync<InvalidOperationException>(() => plans.TransitionAsync(plan, draft.Summary.Plan.Revision, AllocationPlanStatus.Approved));
        var unaffected = draft.Items.GroupBy(row => row.DraftGroupNumber).Single(g => g.Count() == 1).Single();
        actor.Set("Maker", null, maker.Id);
        await plans.AssignAnimalsAsync(plan, draft.Summary.Plan.Revision);
        await Assert.ThrowsAsync<InvalidOperationException>(() => plans.AssignAnimalsAsync(plan, draft.Summary.Plan.Revision));
        draft = await plans.GetAsync(plan);
        Assert.Equal(2, draft.Summary.Issues);
        Assert.Equal(unaffected, Assert.Single(draft.Items, i => i.AnimalTag != null));
        Assert.Single(draft.Items, row => row.Issue == "GROUP_PENDING");
        Assert.Single(draft.Items, row => row.Issue == "SHARE_INELIGIBLE");
        var refreshed = await proxies.ListAsync(peerOrder);
        var replacement = await proxies.CreateAsync(peerOrder, new(Guid.NewGuid(), refreshed.OrderRevision,
            refreshed.Units.Select(u => u.Id).ToList(), evidence.Id, "Test grantor", ProxyAuthorizationKind.Written,
            "New document", now.Date, now.AddDays(3)));
        actor.Set("Reviewer", null, reviewer.Id);
        var revision = (await proxies.ListAsync(peerOrder)).Proxies.Single(p => p.Id == replacement).Revision;
        await proxies.ReviewAsync(peerOrder, replacement, new(revision, evidence.Id, true, "Test review"));
        actor.Set("Maker", null, maker.Id);
        await plans.AssignAnimalsAsync(plan, draft.Summary.Plan.Revision);
        draft = await plans.GetAsync(plan);
        Assert.Equal(0, draft.Summary.Issues);
        Assert.Equal(unaffected, draft.Items.Single(i => i.Id == unaffected.Id));

        // Eski bir taslakta çakışan rezervasyon varsa onay durur, iptal edilince devam eder.
        var collision = new CampaignAllocationPlan { TenantId = id, OperationId = operation, CreatedBy = maker.Id };
        var taken = await db.Set<CampaignAllocationItem>().AsNoTracking().SingleAsync(i => i.Id == unaffected.Id);
        db.AddRange(collision, new CampaignAllocationItem { TenantId = id, PlanId = collision.Id, OperationId = operation,
            ShareId = taken.ShareId, ShareRevision = taken.ShareRevision, SlotId = taken.SlotId, AnimalRevision = taken.AnimalRevision });
        await db.SaveChangesAsync();
        actor.Set("Reviewer", null, reviewer.Id);
        await Assert.ThrowsAsync<InvalidOperationException>(() => plans.TransitionAsync(plan, draft.Summary.Plan.Revision, AllocationPlanStatus.Approved));
        await plans.TransitionAsync(collision.Id, collision.Revision, AllocationPlanStatus.Cancelled);
        await plans.TransitionAsync(plan, draft.Summary.Plan.Revision, AllocationPlanStatus.Approved);
        actor.Set("Maker", null, maker.Id);
        var approved = await plans.GetAsync(plan);
        await plans.TransitionAsync(plan, approved.Summary.Plan.Revision, AllocationPlanStatus.Committed);
        await plans.TransitionAsync(plan, approved.Summary.Plan.Revision, AllocationPlanStatus.Committed);
        Assert.Equal(2, await db.Set<OperationFieldTask>().CountAsync(t => t.PlanId == plan));
        var result = await portal.ReadAsync(owner, null);
        Assert.Equal(2, result.Shares.Select(s => s.AnimalTag).Distinct().Count());
        Assert.All(result.Shares, s =>
        {
            Assert.True(s.VerifiedProxy);
            Assert.NotNull(s.AnimalSlot);
            Assert.Equal(FieldTaskState.Draft, s.FieldStatus);
            Assert.Empty(s.Media);
        });
        Assert.Equal(200m, result.Shares.Sum(s => s.UnitAmount));
        Assert.DoesNotContain("Peer", System.Text.Json.JsonSerializer.Serialize(result));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => portal.ReadAsync(new ClaimsPrincipal(), null));

        var staff = new FieldStaffService(db, registry, scope, actor, new Microsoft.AspNetCore.DataProtection.EphemeralDataProtectionProvider());
        var tasks = new FieldTaskService(db, registry, staff);
        Assert.Empty(await tasks.TargetsAsync(operation));
        var prepared = await tasks.ListAsync(operation);
        var one = prepared.First();
        await Assert.ThrowsAsync<InvalidOperationException>(() => tasks.CreateAsync(new(Guid.NewGuid(), operation, plan,
            one.AnimalId!.Value, "Tekrar", now.AddDays(1))));
        var payment = await db.CampaignOrderPayments.AsNoTracking().Include(p => p.Order).SingleAsync(p => p.OrderId == command.CommandId);
        await Assert.ThrowsAsync<InvalidOperationException>(() => orders.RequestRefundAsync(payment.OrderId,
            new(Guid.NewGuid(), payment.Order.Revision, payment.Id, 100, "Test", evidence.Id)));
        Assert.Empty(await db.CampaignOrderRefunds.ToListAsync());
        var review = new CampaignOperationReview((await operations.ListAsync()).Single().Revision, evidence.Id, "Test");
        await Assert.ThrowsAsync<InvalidOperationException>(() => operations.CloseAsync(operation, review));

        var team = new OrganizationTeam { TenantId = id, Name = "Saha ekibi" };
        var employee = new HrStaff { TenantId = id, TeamId = team.Id, FullName = "Personel" };
        var fieldTeam = new OperationFieldTeam { TenantId = id, OrganizationTeamId = team.Id, OperationId = operation,
            SiteId = site, Capacity = 2, CreatedBy = reviewer.Id };
        var grant = new FieldStaffGrant { TenantId = id, ExpectedTelegramId = 202, FieldTeamId = fieldTeam.Id,
            OperationId = operation, SiteId = site, StaffId = employee.Id, IssuedBy = reviewer.Id,
            EvidenceId = evidence.Id, VerifiedAtUtc = now, ExpiresAtUtc = now.AddDays(1) };
        db.AddRange(team, employee, fieldTeam, grant);
        await db.SaveChangesAsync();
        foreach (var item in prepared)
            await tasks.ManageAsync(item.Id, new(Guid.NewGuid(), item.Revision, FieldTaskState.Assigned, GrantId: grant.Id));
        var mine = await tasks.MineAsync(id, 202);
        Assert.Equal(2, mine.Count);
        Assert.Equal(3, mine.SelectMany(t => t.Shares!).Select(s => s.ShareCode).Distinct().Count());
        Assert.All(mine.SelectMany(t => t.Shares!), s => Assert.True(s.Eligible));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => tasks.MineAsync(id, 203));
        actor.Set("Reviewer", null, reviewer.Id);
        foreach (var task in mine)
        {
            foreach (var state in new[] { FieldTaskState.Accepted, FieldTaskState.Started, FieldTaskState.Submitted })
            {
                var current = (await tasks.ListAsync(operation)).Single(t => t.Id == task.Id);
                var progress = new FieldTaskCommand(Guid.NewGuid(), current.Revision, state);
                await tasks.RecordAsync(id, 202, task.Id, progress, default);
                await tasks.RecordAsync(id, 202, task.Id, progress, default);
            }
            var submitted = (await tasks.ListAsync(operation)).Single(t => t.Id == task.Id);
            await tasks.ManageAsync(task.Id, new(Guid.NewGuid(), submitted.Revision, FieldTaskState.Approved, EvidenceId: evidence.Id));
        }
        Assert.All((await portal.ReadAsync(owner, null)).Shares, s => Assert.Equal(FieldTaskState.Approved, s.FieldStatus));
        var delivered = (await aid.QurbaniGroupsAsync()).Orders[a].Shares;
        var donorShares = (await portal.ReadAsync(owner, null)).Shares;
        Assert.Equal(delivered.Select(s => (s.ShareCode, s.AnimalTag, s.AnimalSlot, s.FieldStatus)),
            donorShares.Select(s => (s.ShareCode, s.AnimalTag, s.AnimalSlot, s.FieldStatus)));
        await operations.CloseAsync(operation, review);
        Assert.Equal(CampaignOperationStatus.Closed, (await operations.ListAsync()).Single().Status);
    }
}
