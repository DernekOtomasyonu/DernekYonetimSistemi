using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using Dernek.Common.Enums;
using Dernek.Data.Persistence;
using Dernek.Data.Tenancy;
using Dernek.Domain.Entities;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace Dernek.Tests;

[Collection(nameof(LocalPortalCollection))]
public sealed class FieldBrowserTests
{
    // Yalnız boş, yerel test ortamı. Ağ kesintisinde dış Telegram SDK'sı yerine sentetik oturum verisi sağlanır.
    [LocalBrowserFact]
    public async Task OfflineTaskAndMediaSurviveReloadAndLoseAccessOnRevocation()
    {
        var url = new Uri(Environment.GetEnvironmentVariable("DERNEK_TEST_BROWSER_URL")!);
        Assert.True(url.IsLoopback && url.Scheme == "http");
        await using var db = new DernekDbContext(new DbContextOptionsBuilder<DernekDbContext>()
            .UseNpgsql(Environment.GetEnvironmentVariable("DERNEK_TEST_BROWSER_DB")!).Options, new TenantContext());
        Assert.StartsWith("dernek_codex_test_", db.Database.GetDbConnection().Database, StringComparison.OrdinalIgnoreCase);
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root != null && !File.Exists(Path.Combine(root.FullName, "Dernek.slnx"))) root = root.Parent;
        Assert.NotNull(root);
        var services = new ServiceCollection();
        services.AddDataProtection().SetApplicationName(Path.Combine(root.FullName, "src", "Dernek.Web") + Path.DirectorySeparatorChar);
        await using var provider = services.BuildServiceProvider();
        var protector = provider.GetRequiredService<IDataProtectionProvider>().CreateProtector("Dernek.Telegram.BotToken.v1");
        var credential = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        var invite = Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
        var fixture = await CreateAssignmentAsync(db, protector.Protect(credential),
            Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(invite))));
        var stamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        const string identity = "{\"id\":101}";
        var key = HMACSHA256.HashData("WebAppData"u8, Encoding.UTF8.GetBytes(credential));
        var signature = HMACSHA256.HashData(key, Encoding.UTF8.GetBytes($"auth_date={stamp}\nuser={identity}"));
        var data = $"auth_date={stamp}&user={Uri.EscapeDataString(identity)}&hash={Convert.ToHexString(signature)}";

        // Davet bir kez kullanılabilir. Başlangıç tarihinden önce görevler açıklanmaz.
        using (var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { BaseAddress = url })
        {
            client.DefaultRequestHeaders.Add("X-Telegram-Init-Data", data);
            var path = $"/telegram/{fixture.Slug}/field";
            using var claim = await client.PostAsJsonAsync(path + "/claim", new { code = invite });
            Assert.Equal(HttpStatusCode.NoContent, claim.StatusCode);
            using var replay = await client.PostAsJsonAsync(path + "/claim", new { code = invite });
            Assert.Equal(HttpStatusCode.Forbidden, replay.StatusCode);
            using var tasks = await client.GetAsync(path + "/tasks");
            Assert.Equal(HttpStatusCode.Forbidden, tasks.StatusCode);
        }
        Assert.Equal(1, await db.CampaignOperations.IgnoreQueryFilters()
            .Where(o => o.Id == fixture.OperationId && o.TenantId == fixture.TenantId)
            .ExecuteUpdateAsync(set => set.SetProperty(o => o.StartUtc, DateTime.UtcNow.AddHours(-1))));

        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new() { Headless = true,
            ExecutablePath = Environment.GetEnvironmentVariable("DERNEK_TEST_BROWSER_EXECUTABLE") });
        await using var context = await browser.NewContextAsync(new() { Locale = "tr-TR", ViewportSize = new() { Width = 390, Height = 844 } });
        await context.RouteAsync("https://telegram.org/**", route => route.AbortAsync());
        await context.AddInitScriptAsync("window.Telegram={WebApp:{ready(){},expand(){},onEvent(){},initDataUnsafe:{user:{id:101}},initData:"
            + System.Text.Json.JsonSerializer.Serialize(data) + "}};");
        var page = await context.NewPageAsync();
        var target = new Uri(url, "/telegram/" + fixture.Slug);
        await page.GotoAsync(target.AbsoluteUri);
        await page.Locator("[data-section=tasks]").ClickAsync();
        var accept = page.GetByRole(AriaRole.Button, new() { Name = "Görevi kabul et" });
        await Assertions.Expect(accept).ToBeVisibleAsync();
        await page.WaitForFunctionAsync("() => !!navigator.serviceWorker.controller");
        await context.SetOfflineAsync(true);
        await accept.ClickAsync();
        await Assertions.Expect(page.Locator("#field-tasks .task-notice")).ToContainTextAsync("teyidi bekliyor");
        await page.Locator(".task-upload summary").ClickAsync();
        // Gerçek tarayıcı bir PNG üretir. Yerel dosya oluşturulmaz.
        var png = await page.EvaluateAsync<string>("() => { const c=document.createElement('canvas');c.width=64;c.height=48;return c.toDataURL().split(',')[1]; }");
        await page.Locator(".task-upload input").SetInputFilesAsync(new FilePayload
            { Name = "test.png", MimeType = "image/png", Buffer = Convert.FromBase64String(png) });
        await page.GetByRole(AriaRole.Button, new() { Name = "Görev medyasını yükle" }).ClickAsync();
        await Assertions.Expect(page.Locator("#field-issues")).ToContainTextAsync("bekleyen medya");
        await page.ReloadAsync();
        await page.Locator("[data-section=tasks]").ClickAsync();
        await Assertions.Expect(page.Locator("#field-tasks .task-notice")).ToContainTextAsync("teyidi bekliyor");
        await Assertions.Expect(page.Locator("#field-issues")).ToContainTextAsync("bekleyen medya");
        Assert.Empty(await db.Set<OperationTaskEvent>().Where(e => e.TaskId == fixture.TaskId).ToListAsync());
        await context.SetOfflineAsync(false);
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Başlangıcı kaydet" })).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator("#field-issues")).ToBeEmptyAsync();
        var events = db.Set<OperationTaskEvent>().Where(e => e.TaskId == fixture.TaskId);
        Assert.Equal(FieldTaskState.Accepted, (await events.SingleAsync()).State);
        var upload = db.Set<FieldMedia>().AsNoTracking().Where(m => m.TaskId == fixture.TaskId);
        var media = await upload.SingleAsync();
        for (var i = 0; i < 60 && media.State is FieldMediaState.Queued or FieldMediaState.Processing; i++)
        {
            await Task.Delay(500);
            media = await upload.SingleAsync();
        }
        Assert.Equal(FieldMediaState.Review, media.State);
        Assert.Equal(1, await db.Set<FieldMediaFile>().CountAsync(f => f.MediaId == media.Id && f.TenantId == media.TenantId));
        Assert.False(await db.Set<FieldMediaPart>().AnyAsync(f => f.MediaId == media.Id && f.TenantId == media.TenantId));

        await context.SetOfflineAsync(true);
        await page.GetByRole(AriaRole.Button, new() { Name = "Başlangıcı kaydet" }).ClickAsync();
        await Assertions.Expect(page.Locator("#field-tasks .task-notice")).ToBeVisibleAsync();
        await db.Set<FieldStaffGrant>().Where(g => g.Id == fixture.GrantId).ExecuteUpdateAsync(s => s.SetProperty(g => g.RevokedAtUtc, DateTime.UtcNow));
        await context.SetOfflineAsync(false);
        await Assertions.Expect(page.Locator("#task-status")).ToContainTextAsync("Saha erişiminiz kapalı");
        await Assertions.Expect(page.Locator("#field-tasks")).ToBeEmptyAsync();
        Assert.False(await page.EvaluateAsync<bool>("() => Object.keys(localStorage).some(k=>k.includes('.command.'))"));
        Assert.Equal(1, await events.CountAsync());
    }

    private static async Task<(string Slug, Guid TaskId, Guid GrantId, Guid TenantId, Guid OperationId)> CreateAssignmentAsync(
        DernekDbContext db, string protectedToken, string inviteHash)
    {
        var now = DateTime.UtcNow;
        var slug = "field-" + Guid.NewGuid().ToString("N")[..8];
        var tenant = new Tenant { Code = slug, Slug = slug, Name = slug, Status = TenantStatus.Active };
        var id = tenant.Id;
        var actor = new AppUser { TenantId = id, Code = "ADMIN", Email = slug + "@example.invalid", Role = UserRole.TenantAdmin };
        var reviewer = new AppUser { TenantId = id, Code = "REVIEW", Email = "review-" + slug + "@example.invalid", Role = UserRole.TenantAdmin };
        var proof = new EvidenceDocument { TenantId = id, Code = "PROOF" };
        var campaign = new Campaign { TenantId = id, Code = "C", Title = "Test", TargetTry = 1000, Status = CampaignStatus.Live };
        var operation = new CampaignOperation { TenantId = id, CampaignId = campaign.Id, AidKind = CampaignAidKind.WaterWell,
            CreatedBy = actor.Id, ApprovedBy = reviewer.Id, ApprovedAtUtc = now, ApprovalEvidenceId = proof.Id,
            StartUtc = now.AddDays(1), EndUtc = now.AddDays(5), Status = CampaignOperationStatus.Active };
        var region = new OperationRegion { TenantId = id, CountryCode = "TR", Name = "Test", NormalizedPath = "TEST", TimeZoneId = "UTC" };
        var site = new OperationSite { TenantId = id, RegionId = region.Id, Name = "Test", NormalizedName = "TEST" };
        var team = new OrganizationTeam { TenantId = id, Name = "Test" };
        var staff = new HrStaff { TenantId = id, TeamId = team.Id, FullName = "Test" };
        var fieldTeam = new OperationFieldTeam { TenantId = id, OrganizationTeamId = team.Id, OperationId = operation.Id,
            SiteId = site.Id, Capacity = 1, CreatedBy = actor.Id };
        var grant = new FieldStaffGrant { TenantId = id, ExpectedTelegramId = 101, FieldTeamId = fieldTeam.Id,
            OperationId = operation.Id, SiteId = site.Id, StaffId = staff.Id, IssuedBy = actor.Id, EvidenceId = proof.Id,
            InviteHash = inviteHash, ExpiresAtUtc = now.AddHours(1) };
        var project = new ProjectEvent { TenantId = id, Title = "Kuyu" };
        var well = new WaterProject { TenantId = id, OperationId = operation.Id, SiteId = site.Id, ProjectEventId = project.Id,
            Target = 100, CreatedBy = actor.Id, Status = WaterProjectStatus.Approved };
        var stage = new WaterStage { TenantId = id, OperationId = operation.Id, SiteId = site.Id, WaterProjectId = well.Id,
            Title = "Teslim belgesi", Weight = 100, DueUtc = now, CreatedBy = actor.Id };
        var task = new OperationFieldTask { TenantId = id, OperationId = operation.Id, SiteId = site.Id, WaterStageId = stage.Id,
            GrantId = grant.Id, CreatedBy = actor.Id, DueUtc = now, State = FieldTaskState.Assigned, Title = stage.Title };
        db.AddRange(tenant, actor, reviewer, proof, campaign, operation, region, site, team, staff, fieldTeam, grant, project, well, stage, task,
            new TelegramSettings { TenantId = id, Code = "TG", Enabled = true, BotId = Random.Shared.NextInt64(1, long.MaxValue),
                VerifiedAtUtc = now, ProtectedBotToken = protectedToken });
        await db.SaveChangesAsync();
        return (slug, task.Id, grant.Id, id, operation.Id);
    }
}
