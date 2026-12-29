using Dernek.Business.Dtos;
using Dernek.Business.Services;
using Dernek.Common.Constants;
using Dernek.Common.Enums;
using Dernek.Data.Persistence;
using Dernek.Data.Tenancy;
using Dernek.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Playwright;

namespace Dernek.Tests;

/// <summary>Yalnızca yerel PostgreSQL kabul veritabanı ve geliştirme oturumlarıyla çalışır.</summary>
[Collection(nameof(LocalPortalCollection))]
public sealed class QurbaniBrowserTests
{
    private static async Task WithBrowserAsync(Func<DernekDbContext, TenantContext, CurrentUserContext, AppUser,
        IBrowser, Uri, List<string>, Task> run)
    {
        var url = new Uri(Environment.GetEnvironmentVariable("DERNEK_TEST_BROWSER_URL")!);
        Assert.True(url.IsLoopback && url.Scheme == "http");
        var connection = new Npgsql.NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable("DERNEK_TEST_BROWSER_DB")!);
        Assert.True(connection.Database?.StartsWith("dernek_codex_test_", StringComparison.Ordinal));
        var tenant = new TenantContext();
        var actor = new CurrentUserContext();
        await using var db = new DernekDbContext(new DbContextOptionsBuilder<DernekDbContext>()
            .UseNpgsql(connection.ConnectionString).Options, tenant);
        var user = await db.Users.AsNoTracking().SingleAsync(x => x.Role == UserRole.Member && x.IsActive);
        var id = user.TenantId!.Value;
        tenant.Set(id, null, null);
        var admin = await db.Users.AsNoTracking().FirstAsync(x => x.TenantId == id && x.Role == UserRole.TenantAdmin &&
            x.IsActive && !db.TenantAccessProfiles.Any(p => p.TenantId == id && p.UserId == x.Id));
        actor.Set("Test", null, admin.Id);
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new()
        {
            Headless = true, ExecutablePath = Environment.GetEnvironmentVariable("DERNEK_TEST_BROWSER_EXECUTABLE")
        });
        var errors = new List<string>();
        await run(db, tenant, actor, user, browser, url, errors);
        Assert.Empty(errors);
    }

    private static async Task<IPage> NewPageAsync(IBrowser browser, Uri url, List<string> errors, bool mobile = true)
    {
        var page = await browser.NewPageAsync(new() { BaseURL = url.AbsoluteUri,
            ViewportSize = mobile ? new() { Width = 390, Height = 844 } : new() { Width = 1440, Height = 960 },
            IsMobile = mobile, HasTouch = mobile, Locale = "tr-TR" });
        page.PageError += (_, _) => errors.Add("Sayfa betiği hatası");
        page.Console += (_, msg) => { if (msg.Type == "error") errors.Add("Tarayıcı hatası"); };
        return page;
    }

    private static async Task<IPage> LoginAsync(IBrowser browser, Uri url, List<string> errors, string path, string home, bool mobile = true)
    {
        var page = await NewPageAsync(browser, url, errors, mobile);
        await page.GotoAsync(path);
        await page.Locator("form.login-form .login-example").ClickAsync();
        await page.WaitForURLAsync(new Uri(url, home).AbsoluteUri);
        return page;
    }

    private static ILocator Button(IPage page, string label) =>
        page.GetByRole(AriaRole.Button, new() { Name = label, Exact = true });
    private static async Task CheckLayoutAsync(IPage page)
    {
        await Assertions.Expect(page.Locator("#blazor-error-ui")).Not.ToBeVisibleAsync();
        Assert.True(await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth <= document.documentElement.clientWidth + 1"));
    }

    private static async Task<Guid> MemberDonorAsync(DernekDbContext db, TenantContext tenant, CurrentUserContext actor, AppUser user)
    {
        var id = user.TenantId!.Value;
        var member = await db.Members.AsNoTracking().SingleAsync(m => m.TenantId == id && m.Id == user.MemberId);
        return await db.Donors.Where(d => d.TenantId == id && d.MemberId == member.Id).Select(d => (Guid?)d.Id).SingleOrDefaultAsync()
            ?? await new MemberService(db, tenant, actor).SaveDonorProfileAsync(null, new(member.Id, member.FullName,
                DonorProfileRules.Individual, "", "", "", "Türkiye", "", "", "", "", "", "Düzenli", "", false,
                false, "", "", false, false, "", ""));
    }

    [LocalBrowserFact]
    public Task SecondCashMovementRequiresReviewInQurbaniAndDonationDetails() =>
        WithBrowserAsync(async (db, tenant, actor, user, browser, url, errors) =>
    {
        var id = user.TenantId!.Value;
        var key = Guid.NewGuid().ToString("N")[..10];
        var donor = new Donor { TenantId = id, Code = "CHECK-" + key, Name = "Mutabakat Testi " + key };
        var proof = new EvidenceDocument { TenantId = id, Code = "PROOF-" + key, Title = "Test " + key };
        var account = new FinanceAccount { TenantId = id, Code = "ACC-" + key, Currency = CurrencyCode.TRY,
            Name = "Kasa " + key, Kind = FinanceAccountKind.Cash };
        db.AddRange(donor, proof, account);
        await db.SaveChangesAsync();
        var finance = new FinanceService(db, tenant, actor);
        var aid = new AidService(db, tenant, actor, finance);
        var record = await aid.AddQurbaniAsync(new("", "", QurbaniPeriod.EidAlAdha, QurbaniType.Obligatory,
            "Türkiye", "Ankara", 1, 100, donor.Id, DonationChannel.Cash, Guid.NewGuid()));
        await aid.SaveQurbaniGroupAsync(new(Guid.NewGuid(), null, "Kontrol " + key, CampaignSpeciesKind.LargeLivestock,
            new Dictionary<Guid, int> { [record] = 1 }));
        var donation = await db.Donations.AsNoTracking().SingleAsync(d => d.TenantId == id && d.QurbaniRecordId == record);
        await finance.ConfirmDonationAsync(donation.Id, account.Id.ToString(), "PAY-" + key,
            paymentEvidenceId: proof.Id, sourceCountry: "TR");
        db.Add(new CashflowEntry { TenantId = id, Code = "SECOND-" + key, DonationId = donation.Id,
            Amount = donation.Amount, Date = donation.Date, Category = CashflowCategory.DonationIncome, Status = MovementStatus.Pending });
        await db.SaveChangesAsync();

        var page = await LoginAsync(browser, url, errors, "/association/login", "/association");
        await page.GotoAsync(AppRoutes.AssociationSacrifice);
        await Assertions.Expect(Button(page, "Kurban Bağışı Ekle")).ToBeEnabledAsync();
        await page.Locator(".qurbani-record-name").Filter(new() { HasText = donor.Name }).ClickAsync();
        var detail = page.GetByRole(AriaRole.Dialog);
        await Assertions.Expect(detail.GetByRole(AriaRole.Alert)).ToContainTextAsync("tek ve uyumlu bir mali hareket");
        await Assertions.Expect(Button(page, "Saha Bağlantısını İncele")).ToHaveCountAsync(0);
        await CheckLayoutAsync(page);

        await page.GotoAsync("/association/modules/donations");
        await Assertions.Expect(Button(page, "Yeni Bağış")).ToBeEnabledAsync();
        await page.Locator(".donation-details-button").Filter(new() { HasText = donor.Name }).ClickAsync();
        await Assertions.Expect(detail.GetByRole(AriaRole.Alert)).ToContainTextAsync("Mutabakat gereklidir");
        await Assertions.Expect(Button(page, "Dekontu Gör")).ToHaveCountAsync(0);
        await CheckLayoutAsync(page);
    });

    [LocalBrowserFact]
    public Task LinkedGroupOnMobileKeepsOneReceiptPerDonorAndOpensFieldAndProxy() =>
        WithBrowserAsync(async (db, tenant, actor, user, browser, url, errors) =>
    {
        var id = user.TenantId!.Value;
        var maker = actor.UserId!.Value;
        var key = Guid.NewGuid().ToString("N")[..10];
        var owner = await MemberDonorAsync(db, tenant, actor, user);
        var reviewer = new AppUser { TenantId = id, Code = "REV-" + key, Role = UserRole.TenantAdmin, Email = $"review-{key}@test.invalid" };
        var proof = new EvidenceDocument { TenantId = id, Code = "PROOF-" + key, Title = "Test " + key };
        var account = new FinanceAccount { TenantId = id, Code = "ACC-" + key, Currency = CurrencyCode.TRY,
            Name = "Kasa " + key, Kind = FinanceAccountKind.Cash };
        var peer = new Donor { TenantId = id, Code = "PEER-" + key, Name = "Diğer " + key };
        db.AddRange(reviewer, proof, account, peer);
        await db.SaveChangesAsync();
        var now = DateTime.UtcNow;
        var place = "Ankara " + key;
        var (operation, _, price, _, _) = await QurbaniDistributionTests.OpenCampaignAsync(
            db, tenant, actor, maker, reviewer.Id, proof.Id, place, "Kurban " + key, now);
        var finance = new FinanceService(db, tenant, actor);
        var aid = new AidService(db, tenant, actor, finance);
        var input = new NewQurbaniDto("", "", QurbaniPeriod.EidAlAdha, QurbaniType.Obligatory,
            "Türkiye", place, 2, 200, owner, DonationChannel.Cash, Guid.NewGuid());
        var first = await aid.AddQurbaniAsync(input);
        var second = await aid.AddQurbaniAsync(input with { DonorId = peer.Id, CommandId = Guid.NewGuid(), Shares = 1, AmountTry = 100 });
        var group = "İç grup " + key;
        await aid.SaveQurbaniGroupAsync(new(Guid.NewGuid(), null, group, CampaignSpeciesKind.LargeLivestock,
            new Dictionary<Guid, int> { [first] = 2, [second] = 1 }));
        var source = await aid.QurbaniGroupsAsync();
        var certificate = source.Records.Single(r => r.Id == first).CertificateNo;
        var other = source.Records.Single(r => r.Id == second).CertificateNo;
        var ids = new[] { source.Donations[first].Id, source.Donations[second].Id };
        actor.Set("Reviewer", null, reviewer.Id);
        foreach (var donation in ids)
            await finance.ConfirmDonationAsync(donation, account.Id.ToString(), $"PAY-{donation:N}",
                paymentEvidenceId: proof.Id, sourceCountry: "TR", paymentDate: now.Date);

        var page = await LoginAsync(browser, url, errors, "/association/login", "/association");
        await page.GotoAsync(AppRoutes.AssociationSacrifice);
        await Assertions.Expect(Button(page, "Kurban Bağışı Ekle")).ToBeEnabledAsync();
        await page.Locator(".qurbani-record-name").Filter(new() { HasText = certificate }).ClickAsync();
        await Button(page, "Saha Bağlantısını İncele").ClickAsync();
        var preview = page.GetByRole(AriaRole.Dialog, new() { Name = "Saha Bağlantısı" });
        await Assertions.Expect(preview).ToContainTextAsync("2 belge · 3 hisse · ₺300");
        await Assertions.Expect(preview).ToContainTextAsync(other);
        await preview.GetByLabel("Onaylı fiyat").SelectOptionAsync(price.ToString());
        await CheckLayoutAsync(page);
        await Button(page, "Kampanyaya Bağla").ClickAsync();
        await Assertions.Expect(preview).Not.ToBeVisibleAsync();
        await Button(page, "Hisseler ve Vekâletler").ClickAsync();
        var proxies = page.GetByRole(AriaRole.Dialog, new() { Name = "Hisseler ve Vekâletler" });
        await Assertions.Expect(Button(page, "Yeni Vekâlet Kaydı")).ToBeEnabledAsync();
        await Assertions.Expect(Button(page, "Birim Kimliklerini Hazırla")).ToBeDisabledAsync();
        await CheckLayoutAsync(page);
        await proxies.Locator(".ui-dialog-close").ClickAsync();
        await Button(page, "Saha planına git").ClickAsync();
        await page.WaitForURLAsync("**/sacrifice-management/field");
        await Assertions.Expect(page.GetByLabel("Kurban kampanyası", new() { Exact = true })).ToHaveValueAsync(operation.ToString());
        await CheckLayoutAsync(page);

        var payments = await db.CampaignOrderPayments.AsNoTracking().Where(x => x.TenantId == id && x.Order.OperationId == operation)
            .Select(x => new { x.DonationId, x.Order.Status }).ToListAsync();
        Assert.Equal(ids.Order(), payments.Select(x => x.DonationId).Order());
        Assert.All(payments, x => Assert.Equal(CampaignOrderStatus.Settled, x.Status));
        Assert.Equal(2, await db.CashflowEntries.CountAsync(x => x.TenantId == id && x.FinanceAccountId == account.Id));
        var portal = await LoginAsync(browser, url, errors, "/member/login", "/member");
        await portal.GotoAsync("/member/aid");
        var reference = portal.Locator(".aid-reference").Filter(new() { HasText = certificate });
        await Assertions.Expect(reference).ToHaveCountAsync(1);
        var card = reference.Locator("..");
        await Assertions.Expect(card.Locator(".aid-totals")).ToContainTextAsync("₺200");
        await card.Locator("summary").ClickAsync();
        await Assertions.Expect(card.Locator(".aid-unit")).ToHaveCountAsync(2);
        await Assertions.Expect(card.GetByText("Geçerli vekâlet bekleniyor", new() { Exact = true })).ToHaveCountAsync(2);
        foreach (var hidden in new[] { other, peer.Name, group }) await Assertions.Expect(portal.GetByText(hidden)).ToHaveCountAsync(0);
        await CheckLayoutAsync(portal);
    });

    [LocalBrowserFact]
    public Task ThreeSharesOnMobilePreserveCentsAndOnlyOwnersSeeTheirGroup() =>
        WithBrowserAsync(async (db, tenant, actor, user, browser, url, errors) =>
    {
        var id = user.TenantId!.Value;
        var memberId = user.MemberId!.Value;
        var donorId = await MemberDonorAsync(db, tenant, actor, user);
        var donor = await db.Donors.AsNoTracking().SingleAsync(x => x.TenantId == id && x.Id == donorId);
        var before = await db.QurbaniRecords.Where(q => q.TenantId == id && q.MemberId == memberId).Select(q => q.Id).ToListAsync();
        var association = await LoginAsync(browser, url, errors, "/association/login", "/association");
        await association.GotoAsync(AppRoutes.AssociationSacrifice);
        await Button(association, "Kurban Bağışı Ekle").ClickAsync();
        await Button(association, "Bağışçı Seç").ClickAsync();
        await association.GetByLabel("Bağışçı adı veya sicil numarası").FillAsync(donor.Code);
        await association.Locator("button.directory-row-label").Filter(new() { HasText = donor.Name }).ClickAsync();
        await Button(association, "Bağışçıyı Seç").ClickAsync();
        await association.GetByRole(AriaRole.Button, new() { Name = "Ülke ·" }).ClickAsync();
        await Button(association, "Türkiye").ClickAsync();
        await association.GetByRole(AriaRole.Button, new() { Name = "İl / Şehir ·" }).ClickAsync();
        await Button(association, "Ankara").ClickAsync();
        await association.GetByLabel("Bağışlanan hisse adedi").FillAsync("3");
        await association.GetByLabel("Bağış tutarı (₺)").FillAsync("100,01");
        const string split = "2 × ₺33,34 + 1 × ₺33,33";
        await Assertions.Expect(association.GetByRole(AriaRole.Dialog).GetByText(split)).ToBeVisibleAsync();
        await CheckLayoutAsync(association);
        await Button(association, "Bağışı Kaydet").ClickAsync();
        await Assertions.Expect(association.GetByText("Kurban bağışı kaydedildi.", new() { Exact = true })).ToBeVisibleAsync();
        var record = await db.QurbaniRecords.AsNoTracking().SingleAsync(q =>
            q.TenantId == id && q.MemberId == memberId && !before.Contains(q.Id));
        Assert.Equal(100.01m, record.AmountTry);
        var donation = await db.Donations.AsNoTracking().SingleAsync(d => d.TenantId == id && d.QurbaniRecordId == record.Id);
        Assert.Equal(DonationStatus.PendingReconciliation, donation.Status);
        Assert.Equal(donorId, donation.DonorId);
        var row = association.GetByRole(AriaRole.Row).Filter(new() { HasText = record.CertificateNo });
        await Assertions.Expect(row.GetByText("3 hisse · Mutabakat bekliyor")).ToBeVisibleAsync();
        Assert.True(await row.Locator(".qurbani-record-amount").EvaluateAsync<bool>(
            "cell => cell.scrollWidth <= cell.clientWidth + 1"));
        await row.GetByRole(AriaRole.Button, new() { Name = "Hisseyi Grupla" }).ClickAsync();
        var dialog = association.GetByRole(AriaRole.Dialog, new() { Name = "Yeni Hisse Grubu" });
        var addGroup = Button(association, "Bu Hisseyle Yeni Grup Oluştur");
        await Assertions.Expect(dialog.Or(addGroup).First).ToBeVisibleAsync();
        if (await addGroup.IsVisibleAsync()) await addGroup.ClickAsync();
        await Assertions.Expect(dialog).ToBeVisibleAsync();
        await dialog.GetByRole(AriaRole.Radio, new() { Name = "Büyükbaş" }).CheckAsync();
        await Assertions.Expect(dialog.GetByText("3 / 7 hisse · 4 boş")).ToBeVisibleAsync();
        var groupName = $"Kabul-{Guid.NewGuid():N}"[..16];
        await dialog.GetByLabel("Grup adı / küpe numarası").FillAsync(groupName);
        await Button(association, $"{donor.Name} hissesini azalt").ClickAsync();
        await CheckLayoutAsync(association);
        await Button(association, "Grubu Kaydet").ClickAsync();
        await Assertions.Expect(dialog).Not.ToBeVisibleAsync();
        var group = await db.Set<QurbaniShareGroup>().AsNoTracking().Include(g => g.Members)
            .SingleAsync(g => g.TenantId == id && g.Name == groupName);
        Assert.Equal(new[] { 1, 2 }, group.Members.Select(m => m.ShareNumber).Order());
        await association.GetByRole(AriaRole.Link, new() { Name = "Bağış Kayıtları" }).ClickAsync();
        await row.GetByRole(AriaRole.Button, new() { Name = $"{donor.Name} bağış ayrıntısı" }).ClickAsync();
        await Assertions.Expect(association.GetByRole(AriaRole.Dialog).GetByText("2 hisse · ₺66,68")).ToBeVisibleAsync();
        await Assertions.Expect(association.GetByRole(AriaRole.Dialog).GetByText("Grup bekleyen 1 hisse · ₺33,33")).ToBeVisibleAsync();
        await Assertions.Expect(Button(association, "Saha Bağlantısını İncele")).ToHaveCountAsync(0);
        await association.GetByRole(AriaRole.Dialog).GetByRole(AriaRole.Link, new() { Name = groupName, Exact = true }).ClickAsync();
        var inspector = association.Locator(".qg-inspector");
        await Assertions.Expect(inspector.Locator("h3")).ToHaveTextAsync(groupName);
        await Assertions.Expect(inspector).ToContainTextAsync("₺66,68");
        await CheckLayoutAsync(association);
        await association.GetByRole(AriaRole.Link, new() { Name = "Kesim Takibi" }).ClickAsync();
        await association.WaitForURLAsync("**/sacrifice-management/field");
        await CheckLayoutAsync(association);

        var portal = await LoginAsync(browser, url, errors, "/member/login", "/member");
        await portal.GotoAsync(AppRoutes.MemberSacrificesProjects);
        var reference = portal.Locator(".aid-reference").Filter(new() { HasText = record.CertificateNo });
        await Assertions.Expect(reference).ToHaveCountAsync(1);
        await Assertions.Expect(reference).ToBeVisibleAsync();
        var distribution = reference.Locator("..").Locator("details");
        await distribution.Locator("summary").ClickAsync();
        await Assertions.Expect(distribution.GetByText(split)).ToBeVisibleAsync();
        await Assertions.Expect(distribution.GetByText("1 hisse grup bekliyor · ₺33,33")).ToBeVisibleAsync();
        await Assertions.Expect(distribution.GetByText("₺66,68")).ToBeVisibleAsync();
        await Assertions.Expect(portal.GetByText(groupName)).ToHaveCountAsync(0);
        await CheckLayoutAsync(portal);
        await portal.GotoAsync("/member/payments");
        await Assertions.Expect(portal.GetByText("Net (TL)", new() { Exact = true }).First).ToBeVisibleAsync();
        await CheckLayoutAsync(portal);
    });

    [LocalBrowserFact]
    public Task SimilarProfilesAreReviewableButNonmemberAccessRemainsSeparate() =>
        WithBrowserAsync(async (db, tenant, actor, user, browser, url, errors) =>
    {
        var id = user.TenantId!.Value;
        var slug = await db.Tenants.Where(t => t.Id == id).Select(t => t.Slug).SingleAsync();
        var key = Guid.NewGuid().ToString("N")[..8];
        // Aynı iletişim bilgisiyle aktarılmış iki eski kaydın para ve hisse hareketleri birleşmemelidir.
        Donor Similar(string prefix) => new()
        {
            TenantId = id, Code = $"{prefix}-{key}", Name = $"Test sicil {key}", Type = DonorProfileRules.Individual,
            Country = "Türkiye", ContactEmail = $"similar-{key}@example.invalid", EmailCommunicationConsent = true
        };
        var owner = Similar("A");
        var other = Similar("B");
        other.Name = owner.Name.ToUpper(System.Globalization.CultureInfo.GetCultureInfo("tr-TR"));
        var proof = new EvidenceDocument { TenantId = id, Code = $"PR-{key}", Title = "Test evidence" };
        db.AddRange(owner, other, proof);
        await db.SaveChangesAsync();
        var aid = new AidService(db, tenant, actor, new FinanceService(db, tenant, actor));
        Task<Guid> Register(Donor donor, decimal amount) => aid.AddQurbaniAsync(new("", "", QurbaniPeriod.EidAlAdha,
            QurbaniType.Obligatory, "Türkiye", "Ankara", 1, amount, donor.Id, DonationChannel.BankTransfer, Guid.NewGuid()));
        var a = await Register(owner, 101.25m);
        var b = await Register(other, 202.75m);
        var sharedName = $"Grup-{key}";
        await aid.SaveQurbaniGroupAsync(new(Guid.NewGuid(), null, sharedName, CampaignSpeciesKind.LargeLivestock,
            new Dictionary<Guid, int> { [a] = 1, [b] = 1 }));
        var references = await db.QurbaniRecords.Where(q => q.TenantId == id && (q.Id == a || q.Id == b))
            .ToDictionaryAsync(q => q.Id, q => q.CertificateNo);

        var admin = await LoginAsync(browser, url, errors, "/association/login", "/association", mobile: false);
        await admin.GotoAsync("/association/modules/members-donors");
        var toggle = admin.GetByRole(AriaRole.Switch, new() { Name = "Benzer kayıtlar" });
        await Assertions.Expect(toggle).ToBeEnabledAsync();
        await toggle.ClickAsync();
        await Assertions.Expect(toggle).ToHaveAttributeAsync("aria-checked", "true");
        await admin.Locator(".ui-grid-search input").FillAsync(key);
        var matching = admin.GetByRole(AriaRole.Row).Filter(new() { HasText = key });
        await Assertions.Expect(matching).ToHaveCountAsync(2);
        await matching.Filter(new() { Has = admin.GetByText(owner.Code, new() { Exact = true }) })
            .GetByRole(AriaRole.Button, new() { Name = "Eşleşen kayıt" }).ClickAsync();
        var edit = admin.GetByRole(AriaRole.Dialog, new() { Name = "Bağışçıyı düzenle" });
        await Assertions.Expect(edit).ToBeVisibleAsync();
        await Assertions.Expect(edit.GetByLabel("Ad soyad (zorunlu)")).ToHaveValueAsync(other.Name);
        await CheckLayoutAsync(admin);

        var relationships = new DonorRelationshipService(db, tenant, actor);
        var request = await relationships.PrepareAsync(owner.Id, new(Guid.NewGuid(), DonorAccessChannel.Email, proof.Id));
        var prepared = Assert.Single((await relationships.ListAsync(owner.Id)).Access);
        var invitation = await relationships.IssueAccessAsync(owner.Id, request, prepared.Revision);
        var page = await NewPageAsync(browser, url, errors);
        await page.GotoAsync("/member/aid");
        var form = page.Locator(".member-code-entry");
        await form.Locator("select").SelectOptionAsync(slug);
        await form.Locator("input[name=code]").ClickAsync();
        await page.Keyboard.InsertTextAsync(invitation);
        await Button(page, "Kayıtlarımı aç").ClickAsync();
        var records = page.Locator(".member-aid-records");
        await Assertions.Expect(records.Locator(".aid-reference")).ToHaveCountAsync(1);
        await Assertions.Expect(records).ToContainTextAsync(references[a]);
        await records.Locator("summary").ClickAsync();
        await Assertions.Expect(records).ToContainTextAsync("₺101,25");
        foreach (var hidden in new[] { references[b], sharedName, other.Code, "₺202,75" })
            await Assertions.Expect(records).Not.ToContainTextAsync(hidden);
        await CheckLayoutAsync(page);

        var issued = Assert.Single((await relationships.ListAsync(owner.Id)).Access);
        await Assert.ThrowsAsync<InvalidOperationException>(() => relationships.RevokeAsync(owner.Id, request, prepared.Revision));
        await relationships.RevokeAsync(owner.Id, request, issued.Revision);
        await relationships.RevokeAsync(owner.Id, request, issued.Revision);
        await page.ReloadAsync();
        await Assertions.Expect(form).ToBeVisibleAsync();
        await Assertions.Expect(records).ToHaveCountAsync(0);
        Assert.Equal(2, await db.Donations.CountAsync(d => d.TenantId == id && (d.DonorId == owner.Id || d.DonorId == other.Id)));
    });
}
