using Dernek.Common.Enums;
using Dernek.Data.Persistence;
using Dernek.Data.Tenancy;
using Dernek.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Playwright;

namespace Dernek.Tests;

// Tarayıcı senaryoları aynı yerel portalı, derneği ve düzenlenebilir kayıtları kullanır.
[CollectionDefinition(nameof(LocalPortalCollection), DisableParallelization = true)]
public sealed class LocalPortalCollection { }

/// <summary>Opt-in browser acceptance, only for a local disposable, development-seeded ERP.</summary>
[Collection(nameof(LocalPortalCollection))]
public sealed class CampaignBrowserTests
{
    [LocalBrowserFact]
    public async Task PlatformReviewOpensTheSelectedPendingMovementWithoutApprovingIt()
    {
        var url = new Uri(Environment.GetEnvironmentVariable("DERNEK_TEST_BROWSER_URL")!);
        Assert.True(url.IsLoopback && url.Scheme == "http");
        var connection = Environment.GetEnvironmentVariable("DERNEK_TEST_BROWSER_DB");
        await using var db = new DernekDbContext(new DbContextOptionsBuilder<DernekDbContext>().UseNpgsql(connection!).Options, new TenantContext());
        Assert.StartsWith("dernek_codex_test_", db.Database.GetDbConnection().Database, StringComparison.OrdinalIgnoreCase);
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new() { Headless = true, ExecutablePath = Environment.GetEnvironmentVariable("DERNEK_TEST_BROWSER_EXECUTABLE") });
        await using var context = await browser.NewContextAsync(new() { Locale = "tr-TR", ViewportSize = new() { Width = 390, Height = 844 } });
        var page = await context.NewPageAsync();
        var denied = await context.APIRequest.PostAsync(new Uri(url, $"/auth/admin-enter-tenant/{Guid.NewGuid()}").AbsoluteUri, new() { MaxRedirects = 0 });
        Assert.Equal(403, denied.Status);
        await page.GotoAsync(new Uri(url, "/admin/login").AbsoluteUri);
        await page.Locator("form.login-form .login-example").ClickAsync();
        await page.WaitForURLAsync("**/admin");
        await page.GotoAsync(new Uri(url, "/admin/movements").AbsoluteUri);
        var form = page.Locator("form[action*='?payment=']").First;
        var target = new Uri(url, await form.GetAttributeAsync("action"));
        Assert.Equal(url.Authority, target.Authority);
        var tenantId = Guid.Parse(target.Segments.Last());
        var paymentId = Guid.Parse(target.Query["?payment=".Length..]);
        var unverified = await context.APIRequest.PostAsync(target.AbsoluteUri, new() { MaxRedirects = 0 });
        Assert.Equal(400, unverified.Status);
        var fields = context.APIRequest.CreateFormData();
        fields.Set("__RequestVerificationToken", await form.Locator("input[name=__RequestVerificationToken]").InputValueAsync());
        var stale = await context.APIRequest.PostAsync(new Uri(url, $"{target.AbsolutePath}?payment={Guid.Empty}").AbsoluteUri, new() { MaxRedirects = 0, Form = fields });
        Assert.Equal(302, stale.Status);
        Assert.Equal("/admin/movements", stale.Headers["location"]);
        await form.GetByRole(AriaRole.Button, new() { Name = "Finansta İncele" }).ClickAsync();
        await page.WaitForURLAsync($"**/association/modules/dues-cashflow?payment={paymentId}");
        var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Ödemeyi Onayla" });
        await Assertions.Expect(dialog.GetByLabel("Ödeme hesabı")).ToBeVisibleAsync();
        var movement = await db.CashflowEntries.IgnoreQueryFilters().AsNoTracking()
            .SingleAsync(c => c.Id == paymentId && c.TenantId == tenantId);
        await Assertions.Expect(dialog.GetByText(movement.Code, new() { Exact = true })).ToBeVisibleAsync();
        Assert.Equal(MovementStatus.Pending, movement.Status);
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Vazgeç", Exact = true }).ClickAsync();
        await Assertions.Expect(dialog).ToBeHiddenAsync();
        await page.Locator("form[action='/auth/exit-impersonation'] button").ClickAsync();
        await page.WaitForURLAsync("**/admin");
        await page.Locator("button[form='portal-logout']:visible").First.ClickAsync();
        await page.WaitForURLAsync(url.GetLeftPart(UriPartial.Authority) + "/");
        var afterLogout = await context.APIRequest.PostAsync(target.AbsoluteUri, new() { MaxRedirects = 0 });
        Assert.Equal(403, afterLogout.Status);
    }

    [LocalBrowserFact]
    public async Task CrowdfundingPermitAndDocumentedCloseOnMobile()
    {
        var url = new Uri(Environment.GetEnvironmentVariable("DERNEK_TEST_BROWSER_URL")!);
        Assert.True(url.IsLoopback && url.Scheme == "http");
        var connection = Environment.GetEnvironmentVariable("DERNEK_TEST_BROWSER_DB");
        await using var db = new DernekDbContext(new DbContextOptionsBuilder<DernekDbContext>().UseNpgsql(connection!).Options, new TenantContext());
        Assert.StartsWith("dernek_codex_test_", db.Database.GetDbConnection().Database, StringComparison.OrdinalIgnoreCase);
        var tenant = await db.Tenants.SingleAsync(x => x.Slug == "dernekotomasyonu");
        var key = Guid.NewGuid().ToString("N")[..8];
        var campaign = new Campaign { TenantId = tenant.Id, Code = $"CF-{key}", Title = $"Test fonu {key}", TargetTry = 1000 };
        var permit = new EvidenceDocument { TenantId = tenant.Id, Code = $"P-{key}", Title = $"İzin {key}" };
        var close = new EvidenceDocument { TenantId = tenant.Id, Code = $"C-{key}", Title = $"Kapanış {key}" };
        db.AddRange(campaign, permit, close);
        await db.SaveChangesAsync();
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new() { Headless = true, ExecutablePath = Environment.GetEnvironmentVariable("DERNEK_TEST_BROWSER_EXECUTABLE") });
        await using var context = await browser.NewContextAsync(new() { Locale = "tr-TR", ViewportSize = new() { Width = 390, Height = 844 } });
        var page = await context.NewPageAsync();
        await page.GotoAsync(new Uri(url, "/association/login").AbsoluteUri);
        await page.Locator("form.login-form .login-example").ClickAsync();
        await page.WaitForURLAsync("**/association");
        await page.GotoAsync(new Uri(url, "/association/modules/campaigns-funding").AbsoluteUri);
        await Assertions.Expect(page.GetByLabel("Dil / Language")).ToBeEnabledAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Kitlesel Fonlama", Exact = true }).ClickAsync();
        var card = page.Locator(".funding-card").Filter(new() { HasText = campaign.Title });
        await card.GetByRole(AriaRole.Button, new() { Name = "İzin Belgesi" }).ClickAsync();
        var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Yardım Toplama İzin Değerlendirmesi" });
        await dialog.GetByLabel("Arşivdeki izin veya değerlendirme belgesi").SelectOptionAsync(permit.Id.ToString());
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Kaydet", Exact = true }).ClickAsync();
        await Assertions.Expect(card.GetByText("İzin değerlendirmesi kayıtlı")).ToBeVisibleAsync();
        await card.GetByRole(AriaRole.Button, new() { Name = "Kapat", Exact = true }).ClickAsync();
        var closing = page.GetByRole(AriaRole.Dialog, new() { Name = "Kampanyayı Kapat" });
        await closing.GetByLabel("Kapanış belgesi").SelectOptionAsync(close.Id.ToString());
        await closing.GetByRole(AriaRole.Button, new() { Name = "Kampanyayı Kapat", Exact = true }).ClickAsync();
        await Assertions.Expect(card.GetByText("Kapalı", new() { Exact = true })).ToBeVisibleAsync();
        var saved = await db.Campaigns.AsNoTracking().SingleAsync(x => x.Id == campaign.Id);
        Assert.NotNull(saved.ClosedAtUtc);
        Assert.Equal(close.Id, saved.CloseoutEvidenceId);
        Assert.Equal(permit.Id, saved.PermitEvidenceId);
    }

    [LocalBrowserFact]
    public async Task MobileCampaignRegionAndEnglishForm()
    {
        var url = new Uri(Environment.GetEnvironmentVariable("DERNEK_TEST_BROWSER_URL")!);
        Assert.True(url.IsLoopback && url.Scheme == "http", "Browser test is restricted to a local test host.");
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions
        {
            Headless = true,
            ExecutablePath = Environment.GetEnvironmentVariable("DERNEK_TEST_BROWSER_EXECUTABLE")
        });
        await using var context = await browser.NewContextAsync(new BrowserNewContextOptions
        {
            ViewportSize = new ViewportSize { Width = 390, Height = 844 },
            IsMobile = true,
            HasTouch = true,
            Locale = "tr-TR"
        });
        var page = await context.NewPageAsync();
        await page.GotoAsync(new Uri(url, "/association/login").AbsoluteUri);
        // The development seed form is prefilled, and this test never supplies real credentials.
        await Assertions.Expect(page.GetByText("Demo hesabı", new() { Exact=true })).ToBeVisibleAsync();
        await page.Locator("form.login-form .login-example").ClickAsync();
        await page.WaitForURLAsync("**/association");
        await page.GotoAsync(new Uri(url, "/association/modules/campaigns-funding").AbsoluteUri);
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Kampanya Yönetimi", Exact=true })).ToBeVisibleAsync();
        // The interactive server circuit must process the language selection.
        var language = page.GetByLabel("Dil / Language");
        await language.SelectOptionAsync("en");
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Campaign management", Exact=true })).ToBeVisibleAsync();
        await page.GetByRole(AriaRole.Button, new() { Name="Regions", Exact=true }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name="New region", Exact=true }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name="Country ·" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name=Dernek.Common.Logic.CountryDirectory.Label("TR", true), Exact=true }).ClickAsync();
        var name = $"Browser region {Guid.NewGuid():N}"[..30];
        await page.GetByLabel("Region name", new() { Exact=true }).FillAsync(name);
        await Assertions.Expect(page.GetByLabel("Time zone", new() { Exact=true })).ToBeDisabledAsync();
        await page.GetByRole(AriaRole.Button, new() { Name="Save", Exact=true }).ClickAsync();
        await Assertions.Expect(page.GetByText(name, new() { Exact=true })).ToBeVisibleAsync();
        await page.GetByRole(AriaRole.Button, new() { Name="Field sites", Exact=true }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name="Field sites", Exact=true })).ToBeVisibleAsync();
        // Grid overflow stays inside its own scroll container rather than widening the viewport.
        var dimensions = await page.EvaluateAsync<int[]>("() => [document.documentElement.scrollWidth, document.documentElement.clientWidth]");
        Assert.True(dimensions[0] <= dimensions[1] + 1, $"Horizontal page overflow: {dimensions[0]} > {dimensions[1]}");
    }

    [LocalBrowserFact]
    public async Task OverviewDuesOpensPaymentFormAndPageTitlesAreVisible()
    {
        var url = new Uri(Environment.GetEnvironmentVariable("DERNEK_TEST_BROWSER_URL")!);
        Assert.True(url.IsLoopback && url.Scheme == "http");
        var database = Environment.GetEnvironmentVariable("DERNEK_TEST_BROWSER_DB");
        Assert.False(string.IsNullOrWhiteSpace(database));
        var tenantContext = new TenantContext();
        await using var db = new DernekDbContext(new DbContextOptionsBuilder<DernekDbContext>().UseNpgsql(database!).Options, tenantContext);
        Assert.StartsWith("dernek_codex_test_", db.Database.GetDbConnection().Database, StringComparison.OrdinalIgnoreCase);
        var tenant = await db.Tenants.SingleAsync(x => x.Slug == "dernekotomasyonu");
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var member = new Member { TenantId = tenant.Id, Code = $"DUE-{suffix}", FullName = $"Test aidat {suffix}", JoinedDate = DateTime.UtcNow, AnnualDuesAmount = 1200, Currency = CurrencyCode.TRY, DuesStatus = DuesStatus.Overdue, MembershipStatus = MembershipStatus.Active };
        var account = new FinanceAccount { TenantId = tenant.Id, Code = $"ACC-{suffix}", Name = $"Test kasa {suffix}", Currency = CurrencyCode.TRY, Kind = FinanceAccountKind.Cash };
        db.AddRange(member, account);
        await db.SaveChangesAsync();
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new() { Headless = true, ExecutablePath = Environment.GetEnvironmentVariable("DERNEK_TEST_BROWSER_EXECUTABLE") });
        await using var context = await browser.NewContextAsync(new() { Locale = "tr-TR", ViewportSize = new() { Width = 1280, Height = 800 } });
        var page = await context.NewPageAsync();
        await page.GotoAsync(new Uri(url, "/association/login").AbsoluteUri);
        await Assertions.Expect(page).ToHaveTitleAsync("Dernek Yönetimi Girişi | DernekOtomasyonu");
        await page.Locator("form.login-form .login-example").ClickAsync();
        await page.WaitForURLAsync("**/association");
        await Assertions.Expect(page).ToHaveTitleAsync("Genel Bakış | DernekOtomasyonu");
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Genel Bakış", Exact = true })).ToBeVisibleAsync();
        var row = page.Locator(".listrow").Filter(new() { HasText = member.FullName });
        await Assertions.Expect(row).ToBeVisibleAsync();
        await row.GetByRole(AriaRole.Button, new() { Name = "Tahsil Et", Exact = true }).ClickAsync();
        await page.WaitForURLAsync("**/dues-cashflow?payment=*");
        await Assertions.Expect(page).ToHaveTitleAsync("Aidat & Nakit Akışı | DernekOtomasyonu");
        await Assertions.Expect(page.GetByText("Ödemeyi Onayla", new() { Exact = true })).ToBeVisibleAsync();
        var paymentDialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Ödemeyi Onayla" });
        await Assertions.Expect(paymentDialog.Locator(".payment-review-header")).ToBeVisibleAsync();
        var desktopSpacing = await paymentDialog.EvaluateAsync<double[]>("""
        dialog => {
            const picker = dialog.querySelector('.ui-evidence-picker').getBoundingClientRect();
            const reference = Array.from(dialog.querySelectorAll('.ui-field')).find(x => x.textContent.includes('Dekont / işlem numarası')).getBoundingClientRect();
            const button = dialog.querySelector('.evidence-picker-actions > button').getBoundingClientRect();
            const select = dialog.querySelector('.evidence-picker-row select').getBoundingClientRect();
            return [picker.top - reference.bottom, button.left - select.right];
        }
        """);
        Assert.True(desktopSpacing[0] >= 12 && desktopSpacing[1] >= 8, $"Form spacing: {string.Join(",", desktopSpacing)}");
        if (Environment.GetEnvironmentVariable("DERNEK_TEST_CAPTURE_UI") == "1")
            await paymentDialog.ScreenshotAsync(new() { Path = "/tmp/codex/dernek-payment-desktop.png" });
        await page.SetViewportSizeAsync(390, 844);
        var mobileSpacing = await paymentDialog.EvaluateAsync<double[]>("""
        dialog => {
            const picker = dialog.querySelector('.ui-evidence-picker').getBoundingClientRect();
            const reference = Array.from(dialog.querySelectorAll('.ui-field')).find(x => x.textContent.includes('Dekont / işlem numarası')).getBoundingClientRect();
            const body = dialog.querySelector('.ui-dialog-body');
            return [picker.top - reference.bottom, body.scrollWidth - body.clientWidth, dialog.getBoundingClientRect().width];
        }
        """);
        Assert.True(mobileSpacing[0] >= 12 && mobileSpacing[1] <= 1 && mobileSpacing[2] <= 390, $"Mobile spacing: {string.Join(",", mobileSpacing)}");
        if (Environment.GetEnvironmentVariable("DERNEK_TEST_CAPTURE_UI") == "1")
            await paymentDialog.ScreenshotAsync(new() { Path = "/tmp/codex/dernek-payment-mobile.png" });
        await page.SetViewportSizeAsync(1280, 800);
        var accountSelect = page.GetByLabel("Ödeme hesabı", new() { Exact = true });
        var selectAppearance = await accountSelect.EvaluateAsync<string>("el => getComputedStyle(el).appearance");
        Assert.Contains(selectAppearance, new[] { "none", "base-select" });
        var selectSpacing = await accountSelect.EvaluateAsync<double[]>("""
        el => {
            const arrow = el.parentElement.querySelector('.ui-select-chevron').getBoundingClientRect();
            const select = el.getBoundingClientRect();
            return [parseFloat(getComputedStyle(el).paddingRight), select.right - arrow.right, arrow.width, select.height];
        }
        """);
        Assert.True(selectSpacing[0] >= 40 && selectSpacing[1] >= 8 && selectSpacing[2] >= 24 && selectSpacing[3] >= 44);
        if (Environment.GetEnvironmentVariable("DERNEK_TEST_CAPTURE_UI") == "1" && selectAppearance == "base-select")
        {
            await accountSelect.ClickAsync();
            await page.ScreenshotAsync(new() { Path = "/tmp/codex/dernek-select-open.png" });
            await accountSelect.PressAsync("Escape");
        }
        await accountSelect.SelectOptionAsync(account.Id.ToString());
        await page.GetByRole(AriaRole.Button, new() { Name = "Yeni Belge Yükle", Exact = true }).ClickAsync();
        await page.GetByLabel("Belge başlığı", new() { Exact = true }).FillAsync($"Test ödeme belgesi {suffix}");
        await page.GetByLabel("Belge dosyası", new() { Exact = true }).SetInputFilesAsync(new FilePayload { Name = "test-proof.pdf", MimeType = "application/pdf", Buffer = System.Text.Encoding.UTF8.GetBytes("%PDF-1.4\nSynthetic test document\n%%EOF") });
        await page.GetByRole(AriaRole.Button, new() { Name = "Arşive Ekle", Exact = true }).ClickAsync();
        await Assertions.Expect(page.GetByLabel("Ödeme belgesi", new() { Exact = true })).Not.ToHaveValueAsync("");
        await page.GetByLabel("Dekont / işlem numarası", new() { Exact = true }).FillAsync($"TEST-{suffix}");
        await paymentDialog.GetByRole(AriaRole.Button, new() { Name = "Onayla", Exact = true }).ClickAsync();
        await Assertions.Expect(page.GetByText("Ödeme mutabakatı kaydedildi.", new() { Exact = true })).ToBeVisibleAsync();
        db.ChangeTracker.Clear();
        Assert.Equal(DuesStatus.Paid, (await db.Members.SingleAsync(x => x.Id == member.Id)).DuesStatus);
        Assert.Single(await db.CashflowEntries.Where(x => x.MemberId == member.Id && x.Category == CashflowCategory.DuesIncome && x.Status == MovementStatus.Approved).ToListAsync());
    }

    [LocalBrowserFact]
    public async Task InventoryReceiptAndDispatchShowActualStockMovements()
    {
        var url = new Uri(Environment.GetEnvironmentVariable("DERNEK_TEST_BROWSER_URL")!);
        Assert.True(url.IsLoopback && url.Scheme == "http");
        var database = Environment.GetEnvironmentVariable("DERNEK_TEST_BROWSER_DB");
        Assert.False(string.IsNullOrWhiteSpace(database));
        var tenantContext = new TenantContext();
        await using var db = new DernekDbContext(new DbContextOptionsBuilder<DernekDbContext>().UseNpgsql(database!).Options, tenantContext);
        Assert.StartsWith("dernek_codex_test_", db.Database.GetDbConnection().Database, StringComparison.OrdinalIgnoreCase);
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new() { Headless = true, ExecutablePath = Environment.GetEnvironmentVariable("DERNEK_TEST_BROWSER_EXECUTABLE") });
        await using var context = await browser.NewContextAsync(new() { Locale = "tr-TR", ViewportSize = new() { Width = 1280, Height = 800 } });
        var page = await context.NewPageAsync();
        await page.GotoAsync(new Uri(url, "/association/login").AbsoluteUri);
        await page.Locator("form.login-form .login-example").ClickAsync();
        await page.WaitForURLAsync("**/association");
        await page.GotoAsync(new Uri(url, "/association/modules/in-kind-aid").AbsoluteUri);
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Depo Stoku", Exact = true })).ToBeVisibleAsync();
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var name = $"Test stok {suffix}";
        await page.GetByRole(AriaRole.Button, new() { Name = "Yeni Stok Girişi", Exact = true }).ClickAsync();
        var intake = page.GetByRole(AriaRole.Dialog, new() { Name = "Ayni Yardım Stok Girişi" });
        await Assertions.Expect(intake).ToBeVisibleAsync();
        await intake.GetByLabel("Malzeme adı").FillAsync(name);
        await intake.GetByLabel("Depo", new() { Exact = true }).FillAsync("Test depo");
        await intake.GetByLabel("Miktar", new() { Exact = true }).FillAsync("20");
        await intake.GetByLabel("Lot kodu").FillAsync($"LOT-{suffix}");
        await intake.GetByLabel("Son kullanma / takip tarihi").FillAsync(DateTime.UtcNow.AddDays(30).ToString("yyyy-MM-dd"));
        await intake.GetByRole(AriaRole.Button, new() { Name = "Kaydet", Exact = true }).ClickAsync();
        var stockRow = page.GetByRole(AriaRole.Row).Filter(new() { HasText = name }).Filter(new() { Has = page.GetByRole(AriaRole.Button, new() { Name = "Sevk Et", Exact = true }) });
        await Assertions.Expect(stockRow).ToBeVisibleAsync();
        await stockRow.GetByRole(AriaRole.Button, new() { Name = "Sevk Et", Exact = true }).ClickAsync();
        var dispatch = page.GetByRole(AriaRole.Dialog, new() { Name = "Stok Sevkiyatı" });
        await Assertions.Expect(dispatch).ToBeVisibleAsync();
        await dispatch.GetByLabel("Sevk Miktarı").FillAsync("21");
        await dispatch.GetByLabel("Sevk hedefi / teslim alan").FillAsync("Test teslim");
        await dispatch.GetByRole(AriaRole.Button, new() { Name = "Sevkiyatı Çıkar", Exact = true }).ClickAsync();
        await Assertions.Expect(dispatch.GetByText("Sevk edilebilir stok miktarını aşamazsınız.", new() { Exact = true })).ToBeVisibleAsync();
        await dispatch.GetByLabel("Sevk Miktarı").FillAsync("5");
        await dispatch.GetByRole(AriaRole.Button, new() { Name = "Sevkiyatı Çıkar", Exact = true }).ClickAsync();
        await Assertions.Expect(dispatch).Not.ToBeVisibleAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Stok Hareketleri", Exact = true }).ClickAsync();
        await Assertions.Expect(page.GetByText("Depo Stok Hareketleri", new() { Exact = true })).ToBeVisibleAsync();
        var movement = page.GetByRole(AriaRole.Row).Filter(new() { HasText = name }).Filter(new() { HasText = "Sevk çıkışı" });
        await Assertions.Expect(movement).ToBeVisibleAsync();
        await Assertions.Expect(movement.GetByText("Test teslim", new() { Exact = true })).ToBeVisibleAsync();
        var stock = await db.InKindInventory.AsNoTracking().SingleAsync(x => x.ItemName == name);
        Assert.Equal(15, stock.StockQty);
        Assert.Equal(2, await db.InventoryMovements.CountAsync(x => x.InventoryId == stock.Id));
        await db.InKindInventory.Where(x => x.Id == stock.Id).ExecuteUpdateAsync(s =>
            s.SetProperty(x => x.ExpiryDate, DateTime.UtcNow.Date.AddDays(-1)));
        await page.ReloadAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Yeni Stok Girişi", Exact = true })).ToBeEnabledAsync();
        await Assertions.Expect(stockRow.GetByText("Tarihi geçti", new() { Exact = true })).ToBeVisibleAsync();
        await Assertions.Expect(stockRow.GetByRole(AriaRole.Button, new() { Name = "Sevk Et", Exact = true })).ToBeDisabledAsync();
    }

    [LocalBrowserFact]
    public async Task CashAidReviewRequiresDocumentAndAcceptsInlineUpload()
    {
        var url = new Uri(Environment.GetEnvironmentVariable("DERNEK_TEST_BROWSER_URL")!);
        Assert.True(url.IsLoopback && url.Scheme == "http");
        var connection = Environment.GetEnvironmentVariable("DERNEK_TEST_BROWSER_DB");
        Assert.False(string.IsNullOrWhiteSpace(connection));
        await using var db = new DernekDbContext(new DbContextOptionsBuilder<DernekDbContext>().UseNpgsql(connection!).Options, new TenantContext());
        Assert.StartsWith("dernek_codex_test_", db.Database.GetDbConnection().Database, StringComparison.OrdinalIgnoreCase);
        var tenant = await db.Tenants.SingleAsync(x => x.Slug == "dernekotomasyonu");
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var aid = new CashAid { TenantId = tenant.Id, Code = $"AID-{suffix}", BeneficiaryName = $"Test yardım {suffix}", HouseholdSize = 2, City = "Test", Country = "Türkiye", AmountTry = 100, Status = CashAidStatus.PendingApproval };
        db.Add(aid); await db.SaveChangesAsync();
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new() { Headless = true, ExecutablePath = Environment.GetEnvironmentVariable("DERNEK_TEST_BROWSER_EXECUTABLE") });
        await using var context = await browser.NewContextAsync(new() { Locale = "tr-TR", ViewportSize = new() { Width = 1280, Height = 800 } });
        var page = await context.NewPageAsync();
        await page.GotoAsync(new Uri(url, "/association/login").AbsoluteUri);
        await page.Locator("form.login-form .login-example").ClickAsync();
        await page.WaitForURLAsync("**/association");
        await page.GotoAsync(new Uri(url, "/association/modules/cash-aid").AbsoluteUri);
        var row = page.GetByRole(AriaRole.Row).Filter(new() { HasText = aid.BeneficiaryName });
        await row.GetByRole(AriaRole.Button, new() { Name = "Ödeme İncelemesi", Exact = true }).ClickAsync();
        var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Yardım Ödeme İncelemesi" });
        await Assertions.Expect(dialog).ToBeVisibleAsync();
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Finansa Gönder", Exact = true }).ClickAsync();
        await Assertions.Expect(dialog.GetByText("Yardım belgesi seçiniz veya yeni belge yükleyiniz.", new() { Exact = true })).ToBeVisibleAsync();
        Assert.False(await db.CashflowEntries.AnyAsync(x => x.CashAidId == aid.Id));
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Yeni Belge Yükle", Exact = true }).ClickAsync();
        await dialog.GetByLabel("Belge başlığı", new() { Exact = true }).FillAsync($"Test yardım belgesi {suffix}");
        await dialog.GetByLabel("Belge dosyası", new() { Exact = true }).SetInputFilesAsync(new FilePayload { Name = "aid-proof.pdf", MimeType = "application/pdf", Buffer = System.Text.Encoding.UTF8.GetBytes("%PDF-1.4\nSynthetic test document\n%%EOF") });
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Arşive Ekle", Exact = true }).ClickAsync();
        await Assertions.Expect(dialog.GetByLabel("Arşivdeki yardım belgesi")).Not.ToHaveValueAsync("");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Finansa Gönder", Exact = true }).ClickAsync();
        await Assertions.Expect(dialog).Not.ToBeVisibleAsync();
        var payment = await db.CashflowEntries.AsNoTracking().SingleAsync(x => x.CashAidId == aid.Id);
        Assert.Equal(MovementStatus.Pending, payment.Status);
        Assert.NotNull(payment.EvidenceDocumentId);
        Assert.Equal(CashAidStatus.UnderReview, (await db.CashAids.AsNoTracking().SingleAsync(x => x.Id == aid.Id)).Status);
    }

    [LocalBrowserFact]
    public async Task MobileEnglishDonorRegistration()
    {
        var url=new Uri(Environment.GetEnvironmentVariable("DERNEK_TEST_BROWSER_URL")!);
        Assert.True(url.IsLoopback && url.Scheme=="http");
        using var playwright=await Playwright.CreateAsync();
        await using var browser=await playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions
        {
            Headless=true,ExecutablePath=Environment.GetEnvironmentVariable("DERNEK_TEST_BROWSER_EXECUTABLE")
        });
        await using var context=await browser.NewContextAsync(new BrowserNewContextOptions
        {
            ViewportSize=new ViewportSize{Width=390,Height=844},IsMobile=true,HasTouch=true,Locale="tr-TR"
        });
        var page=await context.NewPageAsync();
        await page.GotoAsync(new Uri(url,"/association/login").AbsoluteUri);
        await Assertions.Expect(page.GetByText("Demo hesabı",new(){Exact=true})).ToBeVisibleAsync();
        await page.Locator("form.login-form .login-example").ClickAsync();
        await page.WaitForURLAsync("**/association");
        await page.GotoAsync(new Uri(url,"/association/modules/members-donors").AbsoluteUri);
        await Assertions.Expect(page.GetByRole(AriaRole.Heading,new(){Name="Bağışçılar",Exact=true}).First).ToBeVisibleAsync();
        await page.GetByLabel("Dil / Language").SelectOptionAsync("en");
        await Assertions.Expect(page.GetByRole(AriaRole.Heading,new(){Name="Donors",Exact=true}).First).ToBeVisibleAsync();
        await page.GetByRole(AriaRole.Button,new(){Name="New donor",Exact=true}).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name="New person or organization", Exact=true }).ClickAsync();
        var name=$"Browser donor {Guid.NewGuid():N}"[..30];
        await page.GetByLabel("Full name (required)",new(){Exact=true}).FillAsync(name);
        await page.GetByLabel("Email (optional)",new(){Exact=true}).FillAsync("browser@example.invalid");
        await page.GetByRole(AriaRole.Button,new(){Name="Save donor",Exact=true}).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Save donor", Exact = true })).Not.ToBeVisibleAsync();
        await Assertions.Expect(page.GetByText(name, new() { Exact = true })).ToBeVisibleAsync();
        var search = page.GetByLabel("Search donors...");
        await search.FillAsync("missing-" + name);
        await Assertions.Expect(page.GetByText(name, new() { Exact = true })).ToHaveCountAsync(0);
        await search.FillAsync(name);
        await Assertions.Expect(page.GetByText(name,new(){Exact=true})).ToBeVisibleAsync();
        var row=page.GetByRole(AriaRole.Row).Filter(new(){HasText=name});
        await row.GetByRole(AriaRole.Button,new(){Name="Access and CRM",Exact=true}).ClickAsync();
        await Assertions.Expect(page.GetByText("An access request is preparation only; no message, account or portal session is created. A CRM link does not grant access.",new(){Exact=true})).ToBeVisibleAsync();
        var dimensions=await page.EvaluateAsync<int[]>("() => [document.documentElement.scrollWidth, document.documentElement.clientWidth]");
        Assert.True(dimensions[0]<=dimensions[1]+1,$"Horizontal page overflow: {dimensions[0]} > {dimensions[1]}");
    }
}

public sealed class LocalBrowserFactAttribute : FactAttribute
{
    public LocalBrowserFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("DERNEK_TEST_BROWSER_URL")))
            Skip = "Local disposable browser acceptance host not configured.";
    }
}
