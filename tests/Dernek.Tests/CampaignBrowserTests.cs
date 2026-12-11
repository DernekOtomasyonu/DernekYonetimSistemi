using Microsoft.Playwright;

namespace Dernek.Tests;

/// <summary>Opt-in browser acceptance, only for a local disposable, development-seeded ERP.</summary>
public sealed class CampaignBrowserTests
{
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
        await page.Locator("form.login-form button[type=submit]").ClickAsync();
        await page.WaitForURLAsync("**/association");
        await page.GotoAsync(new Uri(url, "/association/modules/campaigns-funding").AbsoluteUri);
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Kampanya Yönetimi", Exact=true })).ToBeVisibleAsync();
        // The interactive server circuit must process the language selection.
        var language = page.GetByLabel("Dil / Language");
        await language.SelectOptionAsync("en");
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Campaign management", Exact=true })).ToBeVisibleAsync();
        await page.GetByRole(AriaRole.Button, new() { Name="New region", Exact=true }).ClickAsync();
        await page.GetByLabel("ISO country code (TR, DE, GB)").FillAsync("TR");
        var name = $"Browser region {Guid.NewGuid():N}"[..30];
        await page.GetByLabel("Region name", new() { Exact=true }).FillAsync(name);
        await page.GetByLabel("IANA time zone (Europe/Istanbul)").FillAsync("Europe/Istanbul");
        await page.GetByRole(AriaRole.Button, new() { Name="Save", Exact=true }).ClickAsync();
        await Assertions.Expect(page.GetByText(name, new() { Exact=true })).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name="Field sites", Exact=true })).ToBeVisibleAsync();
        // Grid overflow stays inside its own scroll container rather than widening the viewport.
        var dimensions = await page.EvaluateAsync<int[]>("() => [document.documentElement.scrollWidth, document.documentElement.clientWidth]");
        Assert.True(dimensions[0] <= dimensions[1] + 1, $"Horizontal page overflow: {dimensions[0]} > {dimensions[1]}");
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
        await page.Locator("form.login-form button[type=submit]").ClickAsync();
        await page.WaitForURLAsync("**/association");
        await page.GotoAsync(new Uri(url,"/association/modules/members-donors").AbsoluteUri);
        await Assertions.Expect(page.GetByRole(AriaRole.Heading,new(){Name="Bağışçılar",Exact=true}).First).ToBeVisibleAsync();
        await page.GetByLabel("Dil / Language").SelectOptionAsync("en");
        await Assertions.Expect(page.GetByRole(AriaRole.Heading,new(){Name="Donors",Exact=true}).First).ToBeVisibleAsync();
        await page.GetByRole(AriaRole.Button,new(){Name="New donor",Exact=true}).ClickAsync();
        await page.GetByLabel("Registration source").SelectOptionAsync("External");
        await page.GetByRole(AriaRole.Switch,new(){Name="Complete electronic receipt details"}).ClickAsync();
        var name=$"Browser donor {Guid.NewGuid():N}"[..30];
        await page.GetByLabel("Full name",new(){Exact=true}).FillAsync(name);
        await page.GetByLabel("Email",new(){Exact=true}).FillAsync("browser@example.invalid");
        await page.GetByRole(AriaRole.Button,new(){Name="Save donor",Exact=true}).ClickAsync();
        await page.GetByLabel("Search donors...").FillAsync(name);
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
