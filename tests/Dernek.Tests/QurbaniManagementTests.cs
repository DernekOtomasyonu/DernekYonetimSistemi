using System.Security.Claims;
using Dernek.Business;
using Dernek.Business.Services;
using Dernek.Client.Components.TenantPortal;
using Dernek.Client.Services;
using Dernek.Common.Constants;
using Dernek.Common.Enums;
using Dernek.Data.Persistence;
using Dernek.Data.Tenancy;
using Dernek.Domain.Entities;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.RenderTree;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;

namespace Dernek.Tests;

#pragma warning disable BL0006
public sealed class QurbaniManagementTests
{
    [Fact]
    public async Task DeleteQurbaniGroup_DissolvesOpenGroup_AndBlocksCompletedOrOtherTenant()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var tenantId = Guid.NewGuid();
        var otherTenantId = Guid.NewGuid();
        var tenant = new TenantContext();
        tenant.Set(tenantId, null, null);
        var user = new CurrentUserContext();
        var actor = new AppUser { TenantId = tenantId, Code = "ADM", Role = UserRole.TenantAdmin, Email = "adm@test.invalid" };
        user.Set("Admin", null, actor.Id);

        await using var db = new DernekDbContext(
            new DbContextOptionsBuilder<DernekDbContext>().UseSqlite(connection).Options, tenant);
        await db.Database.EnsureCreatedAsync();

        var q1 = new QurbaniRecord
        {
            TenantId = tenantId, Code = "Q-1", DonorName = "Ayşe Demir", Country = "TR", Region = "İstanbul",
            Shares = 3, AmountTry = 15000, SlaughterDate = DateTime.UtcNow, QurbaniType = QurbaniType.Obligatory,
            Period = QurbaniPeriod.EidAlAdha
        };
        var q2 = new QurbaniRecord
        {
            TenantId = tenantId, Code = "Q-2", DonorName = "Mehmet Kaya", Country = "TR", Region = "İstanbul",
            Shares = 2, AmountTry = 10000, SlaughterDate = DateTime.UtcNow, QurbaniType = QurbaniType.Obligatory,
            Period = QurbaniPeriod.EidAlAdha, SlaughterStatus = SlaughterStatus.SlaughterCompleted
        };
        db.AddRange(actor, q1, q2);
        await db.SaveChangesAsync();

        var aid = new AidService(db, tenant, user, new FinanceService(db, tenant, user));
        var groupId = Guid.NewGuid();
        await aid.SaveQurbaniGroupAsync(new(groupId, null, "İstanbul #1", CampaignSpeciesKind.LargeLivestock,
            new Dictionary<Guid, int> { [q1.Id] = 2 }));

        var view = await aid.QurbaniGroupsAsync();
        var saved = Assert.Single(view.Groups);
        Assert.Equal(1, Assert.Single(view.Pending).Available);

        // Tenant isolation: another tenant cannot dissolve this group
        tenant.Set(otherTenantId, null, null);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => aid.DeleteQurbaniGroupAsync(groupId, saved.Revision));
        tenant.Set(tenantId, null, null);

        // Stale revision rejected
        await Assert.ThrowsAsync<InvalidOperationException>(() => aid.DeleteQurbaniGroupAsync(groupId, Guid.NewGuid()));

        // Valid dissolve restores all shares back to pending pool
        await aid.DeleteQurbaniGroupAsync(groupId, saved.Revision);
        view = await aid.QurbaniGroupsAsync();
        Assert.Empty(view.Groups);
        Assert.Equal(3, Assert.Single(view.Pending).Available);
        Assert.Contains(await db.AuditLogs.AsNoTracking().ToListAsync(), x => x.Action.Contains("dağıtıldı"));

        // Group containing completed slaughter cannot be dissolved
        var completedGroupId = Guid.NewGuid();
        db.Add(new QurbaniShareGroup { Id = completedGroupId, TenantId = tenantId, Code = "KG-DONE", Name = "Tamamlanan", Species = CampaignSpeciesKind.LargeLivestock, Capacity = 7 });
        db.Add(new QurbaniShareGroupMember { TenantId = tenantId, GroupId = completedGroupId, QurbaniRecordId = q2.Id, ShareNumber = 1, Code = "KH-DONE" });
        await db.SaveChangesAsync();
        await Assert.ThrowsAsync<InvalidOperationException>(() => aid.DeleteQurbaniGroupAsync(completedGroupId, null));
    }

    [Fact]
    public async Task QurbaniSection_ChoosesSpeciesForPendingShareAndExpandsSavedGroup()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var tenant = new Tenant { Code = "T-Q", Name = "Kurban Test Derneği", Slug = "kurban-test" };
        var actor = new AppUser { TenantId = tenant.Id, Role = UserRole.TenantAdmin, Code = "ADMIN", Email = "admin@test.invalid" };
        var qPending = new QurbaniRecord
        {
            TenantId = tenant.Id, Code = "Q-P1", CertificateNo = "KRB-2026-201",
            DonorName = "Marmara Lojistik Vakfı", Country = "Türkiye", Region = "İstanbul",
            Shares = 5, AmountTry = 45000, SlaughterDate = DateTime.UtcNow,
            Period = QurbaniPeriod.EidAlAdha, QurbaniType = QurbaniType.Obligatory
        };

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IJSRuntime, StubJsRuntime>();
        services.AddSingleton<ITenantContext, TenantContext>();
        services.AddSingleton<NavigationManager, StubNavigation>();
        services.AddSingleton<AuthenticationStateProvider>(new StubAuth(tenant.Id, actor.Id));
        services.AddScoped<TenantContextInitializer>();
        services.AddDbContext<DernekDbContext>(o => o.UseSqlite(connection));
        services.AddDernekBusiness();

        await using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DernekDbContext>();
        await db.Database.EnsureCreatedAsync();
        db.AddRange(tenant, actor, qPending);
        await db.SaveChangesAsync();

        await using var renderer = new UiTestRenderer(scope.ServiceProvider);
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var recordsRoot = await renderer.RenderAsync<QurbaniSection>(new Dictionary<string, object?> { ["Section"] = "" });
            var rendered = renderer.AllText(recordsRoot);
            Assert.True(renderer.ContainsText(recordsRoot, "Marmara Lojistik Vakfı"), $"Rendered text did not contain donor. Actual: {rendered}");
            Assert.True(renderer.ContainsText(recordsRoot, "Grup bekliyor"));
            Assert.False(renderer.ContainsText(recordsRoot, "Medyayı Gönder"));

            var groupsRoot = await renderer.RenderAsync<QurbaniSection>(new Dictionary<string, object?> { ["Section"] = "groups" });
            Assert.True(renderer.ContainsText(groupsRoot, "Bekleyen Hisseler"));
            Assert.True(renderer.ContainsText(groupsRoot, "Marmara Lojistik Vakfı"));
            Assert.True(renderer.HasButtonWithAriaPressed(groupsRoot, "Ağaç", "true"));

            await renderer.ClickButtonAsync(groupsRoot, "Grup Oluştur");
            Assert.True(renderer.ContainsText(groupsRoot, "Yeni Hisse Grubu"));
            Assert.True(renderer.ContainsText(groupsRoot, "Tür seçin"));
            Assert.False(renderer.RadioIsChecked(groupsRoot, CampaignSpeciesKind.LargeLivestock));
            Assert.False(renderer.RadioIsChecked(groupsRoot, CampaignSpeciesKind.SmallLivestock));

            await renderer.ChooseSpeciesAsync(groupsRoot, CampaignSpeciesKind.LargeLivestock);
            Assert.True(renderer.RadioIsChecked(groupsRoot, CampaignSpeciesKind.LargeLivestock));
            Assert.True(renderer.ContainsText(groupsRoot, "5 / 7 hisse · 2 boş"));
            await renderer.ClickButtonAsync(groupsRoot, "Marmara Lojistik Vakfı hissesini azalt", "aria-label");
            await renderer.ClickButtonAsync(groupsRoot, "Marmara Lojistik Vakfı hissesini azalt", "aria-label");
            await renderer.ClickButtonAsync(groupsRoot, "Marmara Lojistik Vakfı hissesini azalt", "aria-label");
            await renderer.ClickButtonAsync(groupsRoot, "Marmara Lojistik Vakfı hissesini azalt", "aria-label");
            await renderer.ChooseSpeciesAsync(groupsRoot, CampaignSpeciesKind.SmallLivestock);
            Assert.True(renderer.RadioIsChecked(groupsRoot, CampaignSpeciesKind.SmallLivestock));
            Assert.True(renderer.ContainsText(groupsRoot, "1 / 1 hisse · Tamamlandı"));
            await renderer.ClickButtonAsync(groupsRoot, "Grubu Kaydet");

            var savedGroup = await db.Set<QurbaniShareGroup>().Include(g => g.Members).SingleAsync();
            Assert.Equal(CampaignSpeciesKind.SmallLivestock, savedGroup.Species);
            Assert.Single(savedGroup.Members);
            Assert.False(renderer.HasTreeChild(groupsRoot));

            await renderer.ClickButtonAsync(groupsRoot, $"{savedGroup.Name} hissedarlarını göster", "aria-label");
            Assert.True(renderer.HasTreeChild(groupsRoot));
            await renderer.ClickButtonAsync(groupsRoot, $"{savedGroup.Name} hissedarlarını gizle", "aria-label");
            Assert.False(renderer.HasTreeChild(groupsRoot));
        });
    }

    private sealed class StubJsRuntime : IJSRuntime
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => ValueTask.FromResult(default(TValue)!);
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) => ValueTask.FromResult(default(TValue)!);
    }

    private sealed class StubNavigation : NavigationManager
    {
        public StubNavigation() => Initialize("http://localhost/", "http://localhost/association/modules/sacrifice-management");
        protected override void NavigateToCore(string uri, bool forceLoad) { }
    }

    private sealed class StubAuth(Guid tenantId, Guid userId) : AuthenticationStateProvider
    {
        public override Task<AuthenticationState> GetAuthenticationStateAsync() =>
            Task.FromResult(new AuthenticationState(new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim(ClaimTypes.Name, "Test Admin"), new Claim(ClaimTypes.Role, AppRoles.TenantAdmin),
                 new Claim(AppClaims.TenantId, tenantId.ToString()), new Claim(ClaimTypes.NameIdentifier, userId.ToString())], "test"))));
    }

    private sealed class UiTestRenderer(IServiceProvider services) : Renderer(services, services.GetRequiredService<ILoggerFactory>())
    {
        public override Dispatcher Dispatcher { get; } = Dispatcher.CreateDefault();
        protected override RendererInfo RendererInfo { get; } = new("Test", true);
        protected override Task UpdateDisplayAsync(in RenderBatch renderBatch) => Task.CompletedTask;
        protected override void HandleException(Exception exception) => throw exception;

        public async Task<int> RenderAsync<T>(Dictionary<string, object?> parameters) where T : IComponent
        {
            var root = AssignRootComponentId(InstantiateComponent(typeof(T)));
            await RenderRootComponentAsync(root, ParameterView.FromDictionary(parameters));
            return root;
        }

        private IEnumerable<RenderTreeFrame[]> Trees(int componentId)
        {
            var tree = GetCurrentRenderTreeFrames(componentId);
            var frames = tree.Array.Take(tree.Count).ToArray();
            yield return frames;
            foreach (var child in frames.Where(f => f.FrameType == RenderTreeFrameType.Component))
                foreach (var nested in Trees(child.ComponentId)) yield return nested;
        }

        private static bool MatchesText(RenderTreeFrame frame, string text) =>
            frame.FrameType switch
            {
                RenderTreeFrameType.Text => frame.TextContent.Trim() == text,
                RenderTreeFrameType.Markup => System.Net.WebUtility.HtmlDecode(frame.MarkupContent).Contains(text, StringComparison.Ordinal),
                _ => false
            };

        public string AllText(int root) => string.Join(" | ", Trees(root).SelectMany(t => t)
            .Where(f => f.FrameType is RenderTreeFrameType.Text or RenderTreeFrameType.Markup)
            .Select(f => (f.FrameType == RenderTreeFrameType.Text ? f.TextContent : f.MarkupContent).Trim())
            .Where(s => s.Length > 0));

        public bool ContainsText(int root, string text) => Trees(root).SelectMany(t => t).Any(f => MatchesText(f, text));

        private IEnumerable<(RenderTreeFrame Element, RenderTreeFrame[] Body)> Elements(int root)
        {
            foreach (var tree in Trees(root))
                for (var i = 0; i < tree.Length; i++)
                    if (tree[i].FrameType == RenderTreeFrameType.Element)
                        yield return (tree[i], tree.Skip(i + 1).Take(tree[i].ElementSubtreeLength - 1).ToArray());
        }

        public bool HasButtonWithAriaPressed(int root, string text, string expected) =>
            Elements(root).Any(e => e.Element.ElementName == "button" &&
                e.Body.Any(f => MatchesText(f, text)) &&
                e.Body.TakeWhile(f => f.FrameType == RenderTreeFrameType.Attribute)
                    .Any(f => f.AttributeName == "aria-pressed" && Equals(f.AttributeValue, expected)));

        public Task ClickButtonAsync(int root, string text, string? attribute = null)
        {
            var button = Elements(root).Single(e => e.Element.ElementName == "button" &&
                (attribute is null ? e.Body.Any(f => MatchesText(f, text)) :
                    Attributes(e.Body).Any(f => f.AttributeName == attribute && Equals(f.AttributeValue, text))));
            var onclick = Attributes(button.Body).Single(f => f.AttributeName == "onclick");
            return DispatchEventAsync(onclick.AttributeEventHandlerId, null, new MouseEventArgs());
        }

        public bool RadioIsChecked(int root, CampaignSpeciesKind species) =>
            SpeciesRadio(root, species).Any(f => f.AttributeName == "checked" && Equals(f.AttributeValue, true));

        public Task ChooseSpeciesAsync(int root, CampaignSpeciesKind species)
        {
            var change = SpeciesRadio(root, species).Single(f => f.AttributeName == "onchange");
            return DispatchEventAsync(change.AttributeEventHandlerId, null, new ChangeEventArgs { Value = species.ToString() });
        }

        public bool HasTreeChild(int root) => Elements(root).Any(e => e.Element.ElementName == "tr" &&
            Attributes(e.Body).Any(f => f.AttributeName == "class" && Equals(f.AttributeValue, "qg-tree-child")));

        private IEnumerable<RenderTreeFrame> SpeciesRadio(int root, CampaignSpeciesKind species) => Attributes(
            Elements(root).Single(e => e.Element.ElementName == "input" &&
                Attributes(e.Body).Any(f => f.AttributeName == "value" && Equals(f.AttributeValue?.ToString(), species.ToString())) &&
                Attributes(e.Body).Any(f => f.AttributeName == "type" && Equals(f.AttributeValue, "radio"))).Body);

        private static IEnumerable<RenderTreeFrame> Attributes(IEnumerable<RenderTreeFrame> body) =>
            body.TakeWhile(f => f.FrameType == RenderTreeFrameType.Attribute);
    }
}
#pragma warning restore BL0006
