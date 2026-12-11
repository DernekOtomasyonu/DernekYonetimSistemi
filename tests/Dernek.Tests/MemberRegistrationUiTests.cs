using System.Security.Claims;
using Dernek.Business;
using Dernek.Business.Services;
using Dernek.Client.Components.TenantPortal;
using Dernek.Client.Components.Shared;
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
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;

namespace Dernek.Tests;

// The renderer dispatches actual Blazor event handlers without requiring a browser.
#pragma warning disable BL0006
public sealed class MemberRegistrationUiTests
{
    [Theory]
    [InlineData("bold", 1)]
    [InlineData("quote", 2)]
    [InlineData("indent-increase", 4)]
    [InlineData("indent-decrease", 4)]
    [InlineData("eye", 2)]
    [InlineData("pencil", 2)]
    [InlineData("unlink", 6)]
    public async Task ArticleEditorIcon_RendersCompleteSvg(string name, int expectedShapes)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        using var provider = services.BuildServiceProvider();
        await using var renderer = new TestRenderer(provider);
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderAsync<ArticleEditorIcon>(new Dictionary<string, object?> { ["Name"] = name });
            Assert.Equal(expectedShapes, renderer.SvgShapeCount(root));
        });
    }

    [Fact]
    public async Task CampaignUiCreatesSeasonAndCampaignDrafts()
    {
        using var connection=new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var tenant=new Tenant{Code="T",Name="Test",Slug="test"};
        var actor=new AppUser{TenantId=tenant.Id,Role=UserRole.TenantAdmin,Code="U",Email="admin@test.invalid"};
        var services=new ServiceCollection();services.AddLogging();
        services.AddSingleton<IJSRuntime,TestJsRuntime>();
        services.AddSingleton<ITenantContext,TenantContext>();
        services.AddSingleton<NavigationManager,TestNavigation>();
        services.AddSingleton<AuthenticationStateProvider>(new TestAuth(tenant.Id,actor.Id));
        services.AddScoped<TenantContextInitializer>();
        services.AddDbContext<DernekDbContext>(o=>o.UseSqlite(connection));
        services.AddDernekBusiness();
        using var provider=services.BuildServiceProvider();using var scope=provider.CreateScope();
        var db=scope.ServiceProvider.GetRequiredService<DernekDbContext>();await db.Database.EnsureCreatedAsync();db.AddRange(tenant,actor);await db.SaveChangesAsync();
        await using var renderer=new TestRenderer(scope.ServiceProvider);
        await renderer.Dispatcher.InvokeAsync(async ()=>{
            var root=await renderer.RenderAsync<CampaignOperationsSection>(new Dictionary<string,object?>());
            await renderer.ClickAsync(root,"Yeni Dönem");
            await renderer.InputAsync(root,"Dönem adı","Kış yardımı");
            await renderer.ClickAsync(root,"Kaydet");
            var season=await db.CampaignSeasons.AsNoTracking().SingleAsync();
            Assert.Equal(tenant.Id,season.TenantId);
            Assert.Equal(CampaignSeasonStatus.Draft,season.Status);
            Assert.True(renderer.ContainsText(root,"Kış yardımı"));

            await renderer.ClickAsync(root,"Yeni Bölge");
            await renderer.InputAsync(root,"ISO ülke kodu (TR, DE, GB)","TR");
            await renderer.InputAsync(root,"Bölge adı","İstanbul");
            await renderer.InputAsync(root,"IANA saat dilimi (Europe/Istanbul)","Europe/Istanbul");
            await renderer.ClickAsync(root,"Kaydet");
            var region=await db.OperationRegions.AsNoTracking().SingleAsync();
            Assert.Equal(tenant.Id,region.TenantId);
            Assert.True(renderer.ContainsText(root,"İstanbul"));
            await renderer.ClickAsync(root,"Yeni Saha");
            await renderer.ChangeByLabelAsync(root,"Saha bölgesi",region.Id.ToString());
            await renderer.InputAsync(root,"Saha adı","İstanbul saha noktası");
            await renderer.ClickAsync(root,"Kaydet");
            var site=await db.OperationSites.AsNoTracking().SingleAsync();
            Assert.Equal(region.Id,site.RegionId);
            Assert.True(renderer.ContainsText(root,"İstanbul saha noktası"));

            await renderer.ClickAsync(root,"Yeni Kampanya");
            await renderer.ChangeByLabelAsync(root,"Bölge sicili",region.Id.ToString());
            await renderer.InputAsync(root,"Kampanya adı","Gıda destek kampanyası");
            await renderer.InputAsync(root,"Hedef (TRY)","1500");
            await renderer.ClickAsync(root,"Kaydet");
            var operation=await db.CampaignOperations.AsNoTracking().Include(x=>x.Campaign).SingleAsync();
            Assert.Equal(tenant.Id,operation.TenantId);
            Assert.Equal(CampaignOperationStatus.Draft,operation.Status);
            Assert.Equal(1500m,operation.Campaign.TargetTry);
            Assert.Equal(region.Id,operation.RegionId);
            Assert.Equal("TR",operation.Campaign.Country);
            Assert.True(renderer.ContainsText(root,"Gıda destek kampanyası"));

            await renderer.ClickAsync(root,"Yeni Ürün");
            await renderer.InputAsync(root,"Ürün adı","Gıda paketi");
            await renderer.ClickAsync(root,"Kaydet");
            var product=await db.CampaignProducts.AsNoTracking().SingleAsync();
            Assert.Equal(operation.Id,product.OperationId);
            Assert.True(renderer.ContainsText(root,"Gıda paketi"));

            await renderer.ClickAsync(root,"Yeni Fiyat");
            await renderer.InputAsync(root,"Tutar","250");
            await renderer.ClickAsync(root,"Kaydet");
            var price=await db.CampaignPrices.AsNoTracking().SingleAsync();
            Assert.Equal(product.Id,price.ProductId);
            Assert.Equal(250m,price.Amount);
            Assert.Equal(CampaignPriceStatus.Draft,price.Status);
            var proof=new EvidenceDocument{TenantId=tenant.Id,Code="UI-ARCHIVE",Title="Synthetic archive evidence"};
            db.EvidenceDocuments.Add(proof);await db.SaveChangesAsync();
            await renderer.ClickAsync(root,"Yeni Belge Kaydı");
            await renderer.ChangeByLabelAsync(root,"Kampanya",operation.Id.ToString());
            await renderer.InputAsync(root,"Arşiv referansı","UI-ARCHIVE-1");
            await renderer.ChangeByLabelAsync(root,"Arşiv belgesi",proof.Id.ToString());
            await renderer.ClickAsync(root,"Kaydet");
            Assert.Equal(CampaignEvidenceReviewStatus.Pending,(await db.CampaignEvidenceReviews.AsNoTracking().SingleAsync()).Status);
            Assert.True(renderer.ContainsText(root,"UI-ARCHIVE-1"));
            var english=await renderer.RenderAsync<CampaignOperationsSection>(new Dictionary<string,object?> { ["English"]=true });
            Assert.True(renderer.ContainsText(english,"Campaign management"));
            Assert.True(renderer.ContainsText(english,"Field sites"));
            await renderer.ClickAsync(english,"New season");
            await renderer.InputAsync(english,"Season name","English season");
            await renderer.ClickAsync(english,"Save");
            Assert.True(renderer.ContainsText(english,"English season"));
            Assert.True(await db.CampaignSeasons.AnyAsync(x=>x.Name=="English season"));


        });
    }

    [Fact]
    public async Task SocialAidUiCreatesPendingDelivery()
    {
        using var connection=new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var tenant=new Tenant{Code="T",Name="Test",Slug="test"};
        var actor=new AppUser{TenantId=tenant.Id,Role=UserRole.TenantAdmin,Code="U",Email="admin@test.invalid"};
        var services=new ServiceCollection();services.AddLogging();
        services.AddSingleton<IJSRuntime,TestJsRuntime>();
        services.AddSingleton<ITenantContext,TenantContext>();
        services.AddSingleton<NavigationManager,TestNavigation>();
        services.AddSingleton<AuthenticationStateProvider>(new TestAuth(tenant.Id,actor.Id));
        services.AddScoped<TenantContextInitializer>();
        services.AddDbContext<DernekDbContext>(o=>o.UseSqlite(connection));
        services.AddDernekBusiness();
        using var provider=services.BuildServiceProvider();using var scope=provider.CreateScope();
        var db=scope.ServiceProvider.GetRequiredService<DernekDbContext>();await db.Database.EnsureCreatedAsync();db.AddRange(tenant,actor);await db.SaveChangesAsync();
        await using var renderer=new TestRenderer(scope.ServiceProvider);
        await renderer.Dispatcher.InvokeAsync(async ()=>{
            var root=await renderer.RenderAsync<SocialAidSection>(new Dictionary<string,object?>());
            await renderer.ClickAsync(root,"Yeni Sosyal Yardım");
            await renderer.InputAsync(root,"Yararlanıcı / Grup","Test Ailesi");
            await renderer.InputAsync(root,"Yardım programı","Gıda");
            await renderer.InputAsync(root,"Bölge","İstanbul");
            await renderer.InputAsync(root,"Miktar / Açıklama","2 koli");
            await renderer.InputAsync(root,"Tutar (TRY)","500.25");
            await renderer.InputAsync(root,"Saha sorumlusu","Test görevli");
            await renderer.InputAsync(root,"Teslimat belge referansı","TEST-REF");
            await renderer.ClickAsync(root,"Kaydet");
            var entry=await db.SocialAidTrackings.AsNoTracking().SingleAsync();Assert.Equal(tenant.Id,entry.TenantId);Assert.Equal(500.25m,entry.AmountTry);Assert.Equal(ProofStatus.PendingApproval,entry.ProofStatus);
            Assert.True(renderer.ContainsText(root,"Test Ailesi"));
        });
    }

    [Fact]
    public async Task OverviewWaitsForPermissionsBeforeStartingQueries()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var tenant = new Tenant { Code="T", Name="Test", Slug="test" };
        var user = new AppUser { TenantId=tenant.Id, Role=UserRole.TenantAdmin, Code="U", Email="admin@test.invalid" };
        var member = new Member { TenantId=tenant.Id, Code="M", FullName="Geciken Üye", DuesStatus=DuesStatus.Overdue };
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IJSRuntime, TestJsRuntime>();
        services.AddSingleton<ITenantContext, TenantContext>();
        services.AddSingleton<NavigationManager, TestNavigation>();
        services.AddSingleton<AuthenticationStateProvider>(new TestAuth(tenant.Id,user.Id));
        services.AddScoped<TenantContextInitializer>();
        services.AddDbContext<DernekDbContext>(o=>o.UseSqlite(connection).AddInterceptors(new DelayedQueries()));
        services.AddDernekBusiness();
        using var provider=services.BuildServiceProvider();
        using var scope=provider.CreateScope();
        var db=scope.ServiceProvider.GetRequiredService<DernekDbContext>();
        await db.Database.EnsureCreatedAsync();
        db.AddRange(tenant,user,member);
        await db.SaveChangesAsync();
        await using var renderer=new TestRenderer(scope.ServiceProvider);
        await renderer.Dispatcher.InvokeAsync(async ()=>{
            var root=await renderer.RenderAsync<DernekPortal>(new Dictionary<string,object?>{["Slug"]="overview"});
            Assert.True(renderer.ContainsText(root,"Geciken Üye"));
            Assert.False(renderer.ContainsText(root,"Veriler yüklenemedi. Lütfen tekrar deneyiniz."));
        });
    }

    private sealed class DelayedQueries : Microsoft.EntityFrameworkCore.Diagnostics.DbCommandInterceptor
    {
        public override async ValueTask<Microsoft.EntityFrameworkCore.Diagnostics.InterceptionResult<System.Data.Common.DbDataReader>> ReaderExecutingAsync(
            System.Data.Common.DbCommand command, Microsoft.EntityFrameworkCore.Diagnostics.CommandEventData eventData,
            Microsoft.EntityFrameworkCore.Diagnostics.InterceptionResult<System.Data.Common.DbDataReader> result, CancellationToken cancellationToken=default)
        {
            if(command.CommandText.TrimStart().StartsWith("SELECT",StringComparison.OrdinalIgnoreCase))
                await Task.Delay(15,cancellationToken);
            return result;
        }
    }

    [Fact]
    public async Task DonorRegistrationUi_SelectsMemberAndStoresSeparateNoticeAndConsent()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var tenant = new Tenant { Code = "T-1", Name = "Test Derneği", Slug = "test" };
        var member = new Member { TenantId = tenant.Id, Code = "U-1", FullName = "Üye Bağışçı", Email = "uye@example.test", Phone = "05321112233", TcOrTaxId = "12345678901", City = "İstanbul", District = "Kadıköy", Address = "Test adresi" };
        var actor=new AppUser{TenantId=tenant.Id,Role=UserRole.TenantAdmin,Code="ADMIN",Email="admin@test.invalid"};
        var proof=new EvidenceDocument{TenantId=tenant.Id,Code="TEST-PROOF",Title="Test doğrulama belgesi"};
        var crm=new CrmContact{TenantId=tenant.Id,Code="TEST-CRM",ContactName="Test CRM"};
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddSingleton<IJSRuntime, TestJsRuntime>();
        services.AddSingleton<ITenantContext, TenantContext>();
        services.AddSingleton<NavigationManager, TestNavigation>();
        services.AddSingleton<AuthenticationStateProvider>(new TestAuth(tenant.Id,actor.Id));
        services.AddScoped<TenantContextInitializer>();
        services.AddDbContext<DernekDbContext>(options => options.UseSqlite(connection));
        services.AddDernekBusiness();
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DernekDbContext>();
        await db.Database.EnsureCreatedAsync();
        db.AddRange(tenant, member, actor,proof,crm);
        await db.SaveChangesAsync();
        await using var renderer = new TestRenderer(scope.ServiceProvider);
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderAsync<DernekPortal>(new Dictionary<string, object?> { ["Slug"] = "members-donors" });
            await renderer.ClickAsync(root, "Yeni Bağışçı");
            await renderer.ChangeByLabelAsync(root, "Üye sicili", member.Id.ToString());
            Assert.True(renderer.ContainsText(root, member.FullName));
            await renderer.ClickByLabelAsync(root, "Bağışçıya aydınlatma metni sunuldu");
            await renderer.InputAsync(root, "Aydınlatma Metni Referansı / Sürümü", "Aydınlatma v1");
            await renderer.ChangeByLabelAsync(root, "Aydınlatma Yöntemi", "Elektronik");
            await renderer.ClickByLabelAsync(root, "İsteğe bağlı bilgilendirmeler için e-posta onayı alındı");
            await renderer.InputAsync(root, "Ayrı İletişim Onayı Referansı", "İletişim v1");
            await renderer.ChangeByLabelAsync(root, "İletişim Onayı Yöntemi", "Yazılı");
            await renderer.ClickAsync(root, "Bağışçıyı Kaydet");
            var donor = await db.Donors.AsNoTracking().SingleAsync();
            Assert.Equal(member.Id, donor.MemberId);
            Assert.Equal(member.FullName, donor.Name);
            Assert.Equal(member.TcOrTaxId, donor.IdentityNumber);
            Assert.Equal(member.Phone, donor.ContactPhone);
            Assert.Equal(member.Email, donor.ContactEmail);
            Assert.Null(donor.Address);
            Assert.Equal("Aydınlatma v1", donor.PrivacyNoticeReference);
            Assert.NotNull(donor.PrivacyNoticeProvidedAtUtc);
            Assert.True(donor.EmailCommunicationConsent);
            Assert.False(donor.SmsCommunicationConsent);
            Assert.NotNull(donor.EmailConsentUpdatedAtUtc);
            Assert.Equal("İletişim v1", donor.CommunicationConsentReference);
            Assert.Equal("Test Admin", donor.RegisteredByName);
            Assert.False(renderer.ContainsText(root, member.TcOrTaxId!));
            await renderer.ClickAsync(root, "Düzenle");
            await renderer.ClickByLabelAsync(root, "İsteğe bağlı bilgilendirmeler için e-posta onayı alındı");
            await renderer.ClickAsync(root, "Bağışçıyı Kaydet");
            var updated = await db.Donors.AsNoTracking().SingleAsync();
            Assert.False(updated.EmailCommunicationConsent);
            await renderer.ClickAsync(root,"Erişim ve CRM");
            await renderer.ChangeByLabelAsync(root,"Doğrulama / eşleştirme belgesi",proof.Id.ToString());
            await renderer.ClickAsync(root,"Erişim Talebini Hazırla");
            Assert.Equal(DonorAccessRequestStatus.Prepared,(await db.DonorAccessRequests.AsNoTracking().SingleAsync()).Status);
            Assert.True(renderer.ContainsText(root,"Hazırlandı — gönderilmedi"));
            await renderer.ClickAsync(root,"İptal Et");
            Assert.Equal(DonorAccessRequestStatus.Revoked,(await db.DonorAccessRequests.AsNoTracking().SingleAsync()).Status);
            await renderer.ChangeByLabelAsync(root,"Kayıt işlemi","crm");
            await renderer.ChangeByLabelAsync(root,"CRM kaydı",crm.Id.ToString());
            await renderer.ChangeByLabelAsync(root,"Doğrulama / eşleştirme belgesi",proof.Id.ToString());
            await renderer.ClickAsync(root,"CRM Bağlantısını Kaydet");
            Assert.Equal(crm.Id,(await db.DonorCrmLinks.AsNoTracking().SingleAsync()).CrmContactId);

            Assert.NotNull(updated.EmailConsentUpdatedAtUtc);
            Assert.Equal("Aydınlatma v1", updated.PrivacyNoticeReference);
        });
    }

    [Fact]
    public async Task RegistrationActions_AreSeparateAndPersistTheirOwnFields()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var tenant = new Tenant { Code = "T-1", Name = "Test Derneği", Slug = "test" };
        var donor = new Donor { TenantId = tenant.Id, Code = "D-1", Name = "Test Bağışçı", Type = "Kurumsal" };
        var actor=new AppUser{TenantId=tenant.Id,Role=UserRole.TenantAdmin,Code="ADMIN",Email="admin@test.invalid"};
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IJSRuntime, TestJsRuntime>();
        services.AddSingleton<ITenantContext, TenantContext>();
        services.AddSingleton<NavigationManager, TestNavigation>();
        services.AddSingleton<AuthenticationStateProvider>(new TestAuth(tenant.Id,actor.Id));
        services.AddScoped<TenantContextInitializer>();
        services.AddDbContext<DernekDbContext>(options => options.UseSqlite(connection));
        services.AddDernekBusiness();
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DernekDbContext>();
        await db.Database.EnsureCreatedAsync();
        db.AddRange(tenant, donor, actor);
        await db.SaveChangesAsync();
        await using var renderer = new TestRenderer(scope.ServiceProvider);
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var donationRoot = await renderer.RenderAsync<DernekPortal>(new Dictionary<string, object?> { ["Slug"] = "donations" });
            await renderer.ClickAsync(donationRoot, "Yeni Bağış");
            Assert.False(renderer.HasLabel(donationRoot, "İşlem türü"));
            Assert.False(renderer.HasLabel(donationRoot, "Hisse Adedi"));
            await renderer.ChangeByLabelAsync(donationRoot, "Bağışçı", donor.Id.ToString());
            await renderer.InputAsync(donationRoot, "Tutar", "125.50");
            await renderer.ClickAsync(donationRoot, "Bağışı Kaydet");
            Assert.Equal(125.50m, (await db.Donations.SingleAsync()).Amount);

            var sacrificeRoot = await renderer.RenderAsync<DernekPortal>(new Dictionary<string, object?> { ["Slug"] = "sacrifice-management" });
            await renderer.ClickAsync(sacrificeRoot, "Yeni Kurban Kaydı");
            Assert.False(renderer.HasLabel(sacrificeRoot, "İşlem türü"));
            Assert.False(renderer.HasLabel(sacrificeRoot, "Kampanya / Fon"));
            await renderer.ChangeByLabelAsync(sacrificeRoot, "Bağışçı", donor.Id.ToString());
            await renderer.InputAsync(sacrificeRoot, "Ülke", "Türkiye");
            await renderer.InputAsync(sacrificeRoot, "Bölge", "Bursa");
            await renderer.InputAsync(sacrificeRoot, "Tutar (TRY)", "2500.00");
            await renderer.ClickAsync(sacrificeRoot, "Kurbanı Kaydet");
            Assert.Equal("Bursa", (await db.QurbaniRecords.SingleAsync()).Region);
            Assert.Equal(2, await db.Donations.CountAsync());

            var aidRoot = await renderer.RenderAsync<DernekPortal>(new Dictionary<string, object?> { ["Slug"] = "cash-aid" });
            await renderer.ClickAsync(aidRoot, "Yeni Yardım Dosyası");
            Assert.False(renderer.HasLabel(aidRoot, "İşlem türü"));
            Assert.False(renderer.HasLabel(aidRoot, "Bağışçı"));
            await renderer.InputAsync(aidRoot, "Yararlanıcı / Hane", "Test Hane");
            await renderer.InputAsync(aidRoot, "Şehir", "İstanbul");
            await renderer.InputAsync(aidRoot, "Bölge / İlçe", "Kadıköy");
            await renderer.InputAsync(aidRoot, "Tutar (TRY)", "1500");
            await renderer.ChangeByLabelAsync(aidRoot, "Yardım Sıklığı", nameof(CashAidFrequency.RecurringMonthly));
            await renderer.ClickAsync(aidRoot, "Yardım Dosyasını Kaydet");
            var aid = await db.CashAids.SingleAsync();
            Assert.Equal("Kadıköy", aid.Region);
            Assert.Equal(CashAidFrequency.RecurringMonthly, aid.Frequency);
            Assert.Equal(CashAidStatus.PendingApproval, aid.Status);
        });
    }

    [Fact]
    public async Task NewBranchUi_SavesRefreshesAndRejectsDuplicate()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var tenant = new Tenant { Code = "T-1", Name = "Test Derneği", Slug = "test" };
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IJSRuntime, TestJsRuntime>();
        services.AddSingleton<ITenantContext, TenantContext>();
        services.AddSingleton<NavigationManager, TestNavigation>();
        services.AddSingleton<AuthenticationStateProvider>(new TestAuth(tenant.Id));
        services.AddScoped<TenantContextInitializer>();
        services.AddDbContext<DernekDbContext>(options => options.UseSqlite(connection));
        services.AddDernekBusiness();
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DernekDbContext>();
        await db.Database.EnsureCreatedAsync();
        db.Tenants.Add(tenant);
        await db.SaveChangesAsync();
        await using var renderer = new TestRenderer(scope.ServiceProvider);
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderAsync<BranchesSection>(new Dictionary<string, object?>());
            await renderer.ClickAsync(root, "Yeni Şube");
            Assert.True(renderer.ContainsText(root, "Yeni Şube Kaydı"));
            await renderer.InputAsync(root, "Şube Adı", "Bursa Temsilciliği");
            await renderer.InputAsync(root, "Şehir", "Bursa");
            await renderer.InputAsync(root, "Sorumlu", "Test Sorumlu");
            await renderer.InputAsync(root, "Aylık Bütçe (TL)", "10000.50");
            await renderer.ChangeByLabelAsync(root, "Şube Türü", nameof(BranchType.RepresentativeOffice));
            await renderer.ClickAsync(root, "Şubeyi Kaydet");
            Assert.False(renderer.ContainsText(root, "Yeni Şube Kaydı"));
            Assert.True(renderer.ContainsText(root, "Bursa Temsilciliği"));
            var branch = await db.Branches.AsNoTracking().SingleAsync();
            Assert.Equal(tenant.Id, branch.TenantId);
            Assert.Equal(10000.50m, branch.MonthlyBudgetTry);
            Assert.Equal(BranchType.RepresentativeOffice, branch.Type);
            Assert.Equal(0, branch.MemberCount);
            await renderer.ClickAsync(root, "Yeni Şube");
            await renderer.InputAsync(root, "Şube Adı", "Bursa Temsilciliği");
            await renderer.InputAsync(root, "Şehir", "Bursa");
            await renderer.ClickAsync(root, "Şubeyi Kaydet");
            Assert.True(renderer.ContainsText(root, "Bu isimde bir şube zaten kayıtlı."));
            Assert.Equal(1, await db.Branches.CountAsync());
        });
    }

    [Fact]
    public async Task ProjectContributionUi_SavesReceiptAndDisplaysDonorAndRecorderHistory()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var tenant = new Tenant { Code = "T-1", Name = "Test Derneği", Slug = "test" };
        var donor = new Donor { TenantId = tenant.Id, Code = "D-1", Name = "Kurumsal Bağışçı", Type = "Kurumsal" };
        var project = new ProjectEvent { TenantId = tenant.Id, Code = "P-1", Title = "Proje Testi", BudgetTry = 10000 };
        var actor=new AppUser{TenantId=tenant.Id,Role=UserRole.TenantAdmin,Code="ADMIN",Email="admin@test.invalid"};
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IJSRuntime, TestJsRuntime>();
        services.AddSingleton<ITenantContext, TenantContext>();
        services.AddSingleton<NavigationManager, TestNavigation>();
        services.AddSingleton<AuthenticationStateProvider>(new TestAuth(tenant.Id,actor.Id));
        services.AddScoped<TenantContextInitializer>();
        services.AddDbContext<DernekDbContext>(options => options.UseSqlite(connection));
        services.AddDernekBusiness();
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DernekDbContext>();
        await db.Database.EnsureCreatedAsync();
        db.AddRange(tenant, donor, project,actor);
        await db.SaveChangesAsync();
        await using var renderer = new TestRenderer(scope.ServiceProvider);
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderAsync<ProjectsSection>(new Dictionary<string, object?>());
            await renderer.ClickAsync(root, "Bağış");
            await renderer.ChangeByLabelAsync(root, "Bağışçı", donor.Id.ToString());
            await renderer.InputAsync(root, "Tutar (TRY)", "500.75");
            await renderer.ClickAsync(root, "Bağışı Kaydet");
            var donation = await db.Donations.AsNoTracking().SingleAsync();
            Assert.Equal(project.Id, donation.ProjectId);
            Assert.Equal(donor.Id, donation.DonorId);
            Assert.Equal("Kurumsal", donation.DonorType);
            Assert.Equal("Test Admin", donation.RecordedByName);
            Assert.Equal(500.75m, donation.Amount);
            await renderer.ClickAsync(root, "Detaylar");
            Assert.True(renderer.ContainsText(root, "Onaylanan tahsilat (TL)"));
            Assert.True(renderer.ContainsText(root, donor.Name));
            Assert.True(renderer.ContainsText(root, "Test Admin"));
            Assert.True(renderer.ContainsText(root, donation.ReceiptNo));
            Assert.Single(await db.CashflowEntries.AsNoTracking().Where(c => c.DonationId == donation.Id).ToListAsync());
        });
    }

    [Fact]
    public async Task ContributeDialog_SelectsRegisteredDonorAndPreservesDecimalAmount()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IJSRuntime, TestJsRuntime>();
        using var provider = services.BuildServiceProvider();
        await using var renderer = new TestRenderer(provider);
        var donor = new Donor { Name = "Örnek Şirket", Type = "Kurumsal", Code = "BGC-1" };
        ContributeDialog.ContributionInput? result = null;
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderAsync<ContributeDialog>(new Dictionary<string, object?>
            {
                ["Visible"] = true, ["RequireDonor"] = true, ["Donors"] = new[] { donor },
                ["OnConfirm"] = EventCallback.Factory.Create<ContributeDialog.ContributionInput>(this, value => result = value)
            });
            await renderer.ChangeByLabelAsync(root, "Bağışçı", donor.Id.ToString());
            await renderer.InputAsync(root, "Tutar (TRY)", "1250.50");
            await renderer.ClickAsync(root, "Bağışı Kaydet");
            Assert.NotNull(result);
            Assert.Equal(donor.Id, result!.DonorId);
            Assert.Equal(1250.50m, result.AmountTry);
        });
    }

    [Fact]
    public async Task ProductivityCalendar_SwitchesPeriodsAndOpensTask()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        using var provider = services.BuildServiceProvider();
        await using var renderer = new TestRenderer(provider);
        var date = DateTime.Today;
        var task = new ProductivityTask { Title = "Takvim test görevi", DueDate = date, Workflow = "Planlama", Assignee = "Test" };
        DateTime? chosen = null;
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderAsync<ProductivityCalendar>(new Dictionary<string, object?>
            {
                ["Tasks"] = new[] { task },
                ["NewTask"] = EventCallback.Factory.Create<DateTime>(this, d => chosen = d)
            });
            Assert.True(renderer.ContainsText(root, task.Title));
            await renderer.ClickAsync(root, "Hafta");
            Assert.True(renderer.ContainsText(root, task.Title));
            await renderer.ClickAsync(root, "Gün");
            Assert.True(renderer.ContainsText(root, task.Title));
            await renderer.ClickAsync(root, task.Title);
            Assert.True(renderer.ContainsText(root, "Görev Ayrıntıları"));
            await renderer.ClickAsync(root, "Kapat");
            await renderer.ClickAsync(root, "Yıl");
            Assert.True(renderer.ContainsText(root, date.Year.ToString()));
            await renderer.ClickByLabelAsync(root, $"{date:dd.MM.yyyy}, 1 görev");
            Assert.True(renderer.ContainsText(root, task.Title));
            await renderer.ClickAsync(root, "Görev ekle");
            Assert.Equal(date, chosen);
        });
    }

    [Fact]
    public async Task NewMemberButton_OpensDialogAndSaveRefreshesMemberGrid()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var tenant = new Tenant { Code = "T-1", Name = "Test Derneği", Slug = "test" };
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IJSRuntime, TestJsRuntime>();
        services.AddSingleton<ITenantContext, TenantContext>();
        services.AddSingleton<NavigationManager, TestNavigation>();
        services.AddSingleton<AuthenticationStateProvider>(new TestAuth(tenant.Id));
        services.AddScoped<TenantContextInitializer>();
        services.AddDbContext<DernekDbContext>(options => options.UseSqlite(connection));
        services.AddDernekBusiness();
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DernekDbContext>();
        await db.Database.EnsureCreatedAsync();
        db.Tenants.Add(tenant);
        db.Branches.Add(new Branch { TenantId = tenant.Id, Code = "B-1", Name = "Merkez" });
        await db.SaveChangesAsync();

        await using var renderer = new TestRenderer(scope.ServiceProvider);
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderAsync<DernekPortal>(new Dictionary<string, object?> { ["Slug"] = "members-dues" });
            Assert.False(renderer.ContainsText(root, "Yeni Üye Kaydı (DERBİS)"));
            await renderer.ClickAsync(root, "Yeni Üye Kaydı");
            Assert.True(renderer.ContainsText(root, "Yeni Üye Kaydı (DERBİS)"));

            await renderer.InputAsync(root, "Ad Soyad", "UI Test Üyesi");
            await renderer.InputAsync(root, "E-Posta", "ui-member@example.test");
            await renderer.InputAsync(root, "Telefon", "05320000001");
            await renderer.InputAsync(root, "TC / Vergi No", "12345678901");
            await renderer.InputAsync(root, "İl", "İstanbul");
            await renderer.InputAsync(root, "Adres (DERBİS üye defteri)", "Test Adresi");
            await renderer.InputAsync(root, "Yıllık Aidat", "2500.50");
            await renderer.InputAsync(root, "Doğum Tarihi", "1990-01-02");
            await renderer.InputAsync(root, "Uyruk", "T.C.");
            await renderer.InputAsync(root, "Meslek", "Mühendis");
            await renderer.InputAsync(root, "Komisyon / Görev", "Saha");
            await renderer.InputAsync(root, "Yönetim Kurulu Karar No", "YK-42");
            await renderer.InputAsync(root, "Yönetim Kurulu Karar Tarihi", "2025-01-02");
            await renderer.ClickByLabelAsync(root, "Aidat tahsilat talebi oluştur");
            await renderer.ClickByLabelAsync(root, "KVKK aydınlatması yapıldı (rıza değildir)");
            await renderer.ClickByLabelAsync(root, "Dernek tüzüğü onayı alındı");
            await renderer.ClickAsync(root, "Üyeyi Kaydet");

            Assert.False(renderer.ContainsText(root, "Yeni Üye Kaydı (DERBİS)"));
            Assert.True(renderer.ContainsText(root, "Kayıt başarıyla oluşturuldu."));
            Assert.True(renderer.ContainsText(root, "UI Test Üyesi"));
            var member = await db.Members.AsNoTracking().SingleAsync();
            Assert.Equal(tenant.Id, member.TenantId);
            Assert.Equal(2500.50m, member.AnnualDuesAmount);
            Assert.Equal("Mühendis", member.Profession);
            Assert.Equal("Saha", member.Commission);
            Assert.Equal("YK-42", member.BoardDecisionNo);
            Assert.Equal(new DateTime(1990, 1, 2), member.BirthDate);
            Assert.Equal(new DateTime(2025, 1, 2), member.BoardDecisionDate);
            Assert.Single(await db.CashflowEntries.AsNoTracking().ToListAsync());

            // Form can be reopened, and cancelling creates no extra member.
            await renderer.ClickAsync(root, "Yeni Üye Kaydı");
            Assert.True(renderer.ContainsText(root, "Yeni Üye Kaydı (DERBİS)"));
            await renderer.ClickAsync(root, "Vazgeç");
            Assert.False(renderer.ContainsText(root, "Yeni Üye Kaydı (DERBİS)"));
            Assert.Equal(1, await db.Members.CountAsync());
        });
    }

    [Fact]
    public async Task Grid_SortsPagesSelectsAndExportsOnlySelectedRows()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        var js = new TestJsRuntime();
        services.AddSingleton<IJSRuntime>(js);
        using var provider = services.BuildServiceProvider();
        await using var renderer = new TestRenderer(provider);
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var rows = Enumerable.Range(1, 30).Select(i => new Donor
            {
                Name = $"Person {i:00}", DonationCount = i
            }).ToList();
            var schema = new UiGridSchema<Donor>(x => x.Id,
                [new("Bağışçı", x => x.Name, x => x.Name), new("Adet", x => x.DonationCount, x => x.DonationCount, true)]);
            RenderFragment<Donor> template = row => builder =>
            {
                builder.OpenElement(0, "td"); builder.AddContent(1, row.Name); builder.CloseElement();
                builder.OpenElement(2, "td"); builder.AddContent(3, row.DonationCount); builder.CloseElement();
            };
            var root = await renderer.RenderAsync<UiGrid<Donor>>(new Dictionary<string, object?>
            {
                ["Items"] = rows, ["Schema"] = schema, ["Title"] = "Test Grid", ["RowTemplate"] = template
            });
            Assert.True(renderer.ContainsText(root, "Person 01"));
            Assert.False(renderer.ContainsText(root, "Person 30"));
            await renderer.ClickAsync(root, "Adet");
            await renderer.ClickAsync(root, "Adet");
            Assert.True(renderer.ContainsText(root, "Person 30"));
            Assert.False(renderer.ContainsText(root, "Person 01"));
            await renderer.ChangeByLabelAsync(root, "Sayfa başına satır sayısı", "10");
            Assert.True(renderer.ContainsText(root, "Person 21"));
            Assert.False(renderer.ContainsText(root, "Person 20"));
            await renderer.ClickByLabelAsync(root, "Sonraki sayfa");
            Assert.True(renderer.ContainsText(root, "Person 20"));
            Assert.False(renderer.ContainsText(root, "Person 21"));
            await renderer.ClickByLabelAsync(root, "11. satırı seç");
            Assert.True(renderer.ContainsText(root, "Seçilenleri aktar"));
            await renderer.ClickAsync(root, "Seçilenleri aktar");
            Assert.Equal("dernekUi.downloadCsv", js.Identifier);
            var csv = Assert.IsType<string>(js.Arguments![1]);
            Assert.Contains("Person 20", csv);
            Assert.DoesNotContain("Person 19", csv);
            Assert.DoesNotContain("Person 30", csv);
            await renderer.ClickByLabelAsync(root, "Satır yoğunluğunu değiştir");
            Assert.True(renderer.ContainsText(root, "Rahat"));

            await renderer.TypeByLabelAsync(root, "Bağışçı filtrele", "Person 20");
            Assert.True(renderer.ContainsText(root, "Person 20"));
            Assert.False(renderer.ContainsText(root, "Person 19"));
            await renderer.TypeByLabelAsync(root, "Adet filtrele", "99");
            Assert.False(renderer.ContainsText(root, "Person 20"));
            await renderer.ClickByLabelAsync(root, "Sütun filtrelerini temizle");
            Assert.True(renderer.ContainsText(root, "Person 30"));
        });
    }

    [Fact]
    public void GridCsv_ExportsOnlyDeclaredFieldsAndEscapesSpreadsheetFormulas()
    {
        var donor = new Donor { Name = "=1+1", DonationCount = 3, Code = "HIDDEN" };
        var csv = GridCsv.Create(GridSchemas.Donors, [donor]);
        Assert.Contains("'=1+1", csv);
        Assert.DoesNotContain("HIDDEN", csv);
        var privateCsv = GridCsv.Create(GridSchemas.Donors, new[] { new Donor { Name = "Profil", IdentityNumber = "12345678901", ContactPhone = "05321112233", ContactEmail = "private@example.test" } });
        Assert.DoesNotContain("12345678901", privateCsv);
        Assert.DoesNotContain("05321112233", privateCsv);
        Assert.DoesNotContain("private@example.test", privateCsv);
    }

    [Fact]
    public async Task OrganizationSettings_EditAndSaveBothProfilePages()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var tenant = new Tenant { Code = "T-1", Name = "Test Derneği", LegalTitle = "Test Derneği", Slug = "test" };
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IJSRuntime, TestJsRuntime>();
        services.AddSingleton<ITenantContext, TenantContext>();
        services.AddSingleton<NavigationManager, TestNavigation>();
        services.AddSingleton<AuthenticationStateProvider>(new TestAuth(tenant.Id));
        services.AddScoped<TenantContextInitializer>();
        services.AddDbContext<DernekDbContext>(options => options.UseSqlite(connection));
        services.AddDernekBusiness();
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DernekDbContext>();
        await db.Database.EnsureCreatedAsync();
        db.Tenants.Add(tenant);
        await db.SaveChangesAsync();
        await using var renderer = new TestRenderer(scope.ServiceProvider);
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderAsync<OrganizationProfileSection>(new Dictionary<string, object?>());
            await renderer.InputAsync(root, "Dernek Adı", "Güncellenen Dernek");
            await renderer.InputAsync(root, "E-posta", "info@example.test");
            await renderer.ClickAsync(root, "Değişiklikleri Kaydet");
            Assert.True(renderer.ContainsText(root, "Değişiklikler kaydedildi."));
            var social = await renderer.RenderAsync<OrganizationProfileSection>(new Dictionary<string, object?> { ["SocialProfiles"] = true });
            await renderer.InputAsync(social, "Instagram", "https://instagram.com/example");
            await renderer.InputAsync(social, "ResearchCave", "https://researchcave.example/profile");
            await renderer.InputAsync(social, "Web sitesi adresi", "example.test");
            await renderer.ClickAsync(social, "Değişiklikleri Kaydet");
            Assert.True(renderer.ContainsText(social, "Değişiklikler kaydedildi."));
            db.ChangeTracker.Clear();
            var saved = await db.Tenants.SingleAsync();
            Assert.Equal("Güncellenen Dernek", saved.Name);
            Assert.Equal("info@example.test", saved.ContactEmail);
            Assert.Equal("https://example.test", saved.WebsiteUrl);
            Assert.Equal("https://instagram.com/example", saved.InstagramUrl);
            Assert.Equal("https://researchcave.example/profile", saved.ResearchCaveUrl);
        });
    }

    [Fact]
    public async Task TeamManagementUi_CreatesTeamAndAddsAndEditsStaff()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var tenant = new Tenant { Code = "T-1", Name = "Team Test", Slug = "team-test" };
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IJSRuntime, TestJsRuntime>();
        services.AddSingleton<ITenantContext, TenantContext>();
        services.AddSingleton<NavigationManager, TestNavigation>();
        services.AddSingleton<AuthenticationStateProvider>(new TestAuth(tenant.Id));
        services.AddScoped<TenantContextInitializer>();
        services.AddDbContext<DernekDbContext>(options => options.UseSqlite(connection));
        services.AddDernekBusiness();
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DernekDbContext>();
        await db.Database.EnsureCreatedAsync();
        db.Tenants.Add(tenant); await db.SaveChangesAsync();
        await using var renderer = new TestRenderer(scope.ServiceProvider);
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderAsync<TeamManagementSection>(new Dictionary<string, object?>());
            Assert.True(renderer.ContainsText(root, "Yönetim Kurulu"));
            await renderer.ClickAsync(root, "Yeni Ekip");
            await renderer.InputAsync(root, "Ekip Adı", "Eğitim Ekibi");
            await renderer.ClickAsync(root, "Ekibi Kaydet");
            Assert.True(renderer.ContainsText(root, "Eğitim Ekibi"));
            await renderer.ClickAsync(root, "Yeni Personel");
            await renderer.InputAsync(root, "Ad Soyad", "UI Personel");
            await renderer.InputAsync(root, "Görev / Unvan", "Koordinatör");
            await renderer.ArticleInputAsync(root, ArticleContent.Marker + "<h2>Hakkında</h2><p>Test deneyimi</p>");
            await renderer.ClickAsync(root, "Personeli Kaydet");
            Assert.True(renderer.ContainsText(root, "UI Personel"));
            await renderer.ClickAsync(root, "Düzenle");
            await renderer.InputAsync(root, "Görev / Unvan", "Başkan");
            await renderer.ClickAsync(root, "Personeli Kaydet");
            Assert.True(renderer.ContainsText(root, "Başkan"));
            var staff = await db.HrStaff.AsNoTracking().SingleAsync();
            Assert.Equal(tenant.Id, staff.TenantId);
            Assert.Equal("Başkan", staff.Role);
            Assert.Contains("<h2>Hakkında</h2>", ArticleContent.ToHtml(staff.Bio));
        });
    }

    [Fact]
    public async Task PrivacyUi_UsesSharedRichEditorAndPersistsFormattedContent()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var tenant = new Tenant { Code = "T-PRV", Name = "Privacy Test", Slug = "privacy-test" };
        var actor = new AppUser { TenantId = tenant.Id, Role = UserRole.TenantAdmin, Email = "privacy@test.org", FullName = "Test Admin" };
        var services = new ServiceCollection();
        services.AddLogging(); services.AddSingleton<IJSRuntime, TestJsRuntime>();
        services.AddSingleton<ITenantContext, TenantContext>(); services.AddSingleton<NavigationManager, TestNavigation>();
        services.AddSingleton<AuthenticationStateProvider>(new TestAuth(tenant.Id, actor.Id)); services.AddScoped<TenantContextInitializer>();
        services.AddDbContext<DernekDbContext>(options => options.UseSqlite(connection)); services.AddDernekBusiness();
        using var provider = services.BuildServiceProvider(); using var scope = provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DernekDbContext>(); await db.Database.EnsureCreatedAsync();
        db.Tenants.Add(tenant); db.Users.Add(actor); await db.SaveChangesAsync();
        await using var renderer = new TestRenderer(scope.ServiceProvider);
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderAsync<ComplianceSection>(new Dictionary<string, object?> { ["Slug"] = "privacy" });
            await renderer.ClickAsync(root, "Yeni Kayıt");
            Assert.True(renderer.HasLabel(root, "Kalın"));
            Assert.False(renderer.HasElement(root, "textarea"));
            await renderer.InputAsync(root, "Başlık", "Üyelik Aydınlatma");
            await renderer.InputAsync(root, "Sürüm", "1");
            await renderer.InputAsync(root, "İşleme amacı", "Üyelik");
            await renderer.InputAsync(root, "Hukuki işleme şartı", "Kanuni yükümlülük");
            await renderer.InputAsync(root, "Veri sorumlusu kimliği ve iletişim", "Dernek");
            await renderer.InputAsync(root, "İşlenen veri kategorileri", "Kimlik");
            await renderer.InputAsync(root, "Toplama yöntemi", "Yazılı");
            await renderer.InputAsync(root, "Aktarım alıcıları ve amaçları (yoksa belirtiniz)", "Yok");
            await renderer.InputAsync(root, "İlgili kişi hakları ve başvuru yolu", "Başvuru adresi");
            await renderer.ArticleInputAsync(root, ArticleContent.Marker + "<h2>Aydınlatma</h2><p><strong>Veri sorumlusu</strong></p><ul><li>Bilgi</li></ul>");
            await renderer.ClickAsync(root, "Kaydet");
            var document = await db.PrivacyDocuments.AsNoTracking().SingleAsync();
            Assert.Contains("<h2>Aydınlatma</h2>", ArticleContent.ToHtml(document.Content));
            Assert.Contains("<strong>Veri sorumlusu</strong>", ArticleContent.ToHtml(document.Content));
            Assert.Contains("<li>Bilgi</li>", ArticleContent.ToHtml(document.Content));
        });
    }

    private sealed class TestJsRuntime : IJSRuntime
    {
        public string? Identifier { get; private set; }
        public object?[]? Arguments { get; private set; }
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
        {
            Identifier = identifier;
            Arguments = args;
            return ValueTask.FromResult(default(TValue)!);
        }
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
        {
            Identifier = identifier;
            Arguments = args;
            return ValueTask.FromResult(default(TValue)!);
        }
    }

    private sealed class TestNavigation : NavigationManager
    {
        public TestNavigation() => Initialize("http://localhost/", "http://localhost/association/modules/members-dues");
        protected override void NavigateToCore(string uri, bool forceLoad) => throw new NotSupportedException();
    }

    [Fact]
    public async Task ChangedAuthenticationClearsStaleTenantAndActor()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var tenant = new TenantContext();
        var actor = new CurrentUserContext();
        await using var db = new DernekDbContext(new DbContextOptionsBuilder<DernekDbContext>().UseSqlite(connection).Options, tenant);
        await db.Database.EnsureCreatedAsync();
        var organization = new Tenant { Code = "AUTH", Slug = "auth" };
        var userId = Guid.NewGuid();
        db.Add(organization);
        db.Add(new Donor { TenantId = organization.Id, Code = "DONOR", Name = "Test donor" });
        await db.SaveChangesAsync();
        var auth = new TestAuth(organization.Id, userId);
        using var initializer = new TenantContextInitializer(auth, tenant, actor, new AuthService(db), new TestNavigation());
        Assert.NotNull(await initializer.ApplyAsync());
        Assert.Equal(organization.Id, tenant.TenantId);
        Assert.Equal(userId, actor.UserId);
        Assert.Single(await db.Donors.ToListAsync());
        auth.SignOut();
        Assert.Equal(Guid.Empty, tenant.TenantId);
        Assert.Null(actor.UserId);
        Assert.Empty(await db.Donors.AsNoTracking().ToListAsync());
        Assert.Null(await initializer.ApplyAsync());
    }

    private sealed class TestAuth(Guid tenantId, Guid? userId = null) : AuthenticationStateProvider
    {
        private bool _signedOut;
        public void SignOut() { _signedOut = true; NotifyAuthenticationStateChanged(Task.FromResult(new AuthenticationState(new ClaimsPrincipal(new ClaimsIdentity())))); }
        public override Task<AuthenticationState> GetAuthenticationStateAsync() =>
            _signedOut ? Task.FromResult(new AuthenticationState(new ClaimsPrincipal(new ClaimsIdentity()))) :
            Task.FromResult(new AuthenticationState(new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim(ClaimTypes.Name, "Test Admin"), new Claim(ClaimTypes.Role, AppRoles.TenantAdmin),
                 new Claim(AppClaims.TenantId, tenantId.ToString()), new Claim(ClaimTypes.NameIdentifier, userId?.ToString() ?? "")], "test"))));
    }

    private sealed class TestRenderer(IServiceProvider services) : Renderer(services, services.GetRequiredService<ILoggerFactory>())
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
                RenderTreeFrameType.Markup => System.Net.WebUtility.HtmlDecode(frame.MarkupContent).Trim() == text,
                _ => false
            };

        public int SvgShapeCount(int root) => Trees(root).SelectMany(t => t).Sum(f =>
            f.FrameType == RenderTreeFrameType.Element && f.ElementName is "path" or "line" or "circle" or "rect" or "polyline" or "polygon" ? 1 :
            f.FrameType == RenderTreeFrameType.Markup ? System.Text.RegularExpressions.Regex.Matches(f.MarkupContent, @"<(path|line|circle|rect|polyline|polygon)\b").Count : 0);

        public bool HasElement(int root, string name) => Elements(root).Any(x => x.Element.ElementName == name);

        public bool ContainsText(int root, string text) => Trees(root).SelectMany(t => t)
            .Any(f => MatchesText(f, text));

        private IEnumerable<(RenderTreeFrame Element, RenderTreeFrame[] Body)> Elements(int root)
        {
            foreach (var tree in Trees(root))
                for (var i = 0; i < tree.Length; i++)
                    if (tree[i].FrameType == RenderTreeFrameType.Element)
                        yield return (tree[i], tree.Skip(i + 1).Take(tree[i].ElementSubtreeLength - 1).ToArray());
        }

        private static RenderTreeFrame Attribute(RenderTreeFrame[] body, string name) =>
            body.TakeWhile(f => f.FrameType == RenderTreeFrameType.Attribute).Single(f => f.AttributeName == name);

        public Task ClickAsync(int root, string text)
        {
            var button = Elements(root).Single(e => e.Element.ElementName == "button" &&
                e.Body.Any(f => MatchesText(f, text)));
            return DispatchEventAsync(Attribute(button.Body, "onclick").AttributeEventHandlerId, null, new MouseEventArgs());
        }

        public bool HasLabel(int root, string label) => Elements(root).Any(e =>
            e.Body.TakeWhile(f => f.FrameType == RenderTreeFrameType.Attribute)
                .Any(f => f.AttributeName == "aria-label" && Equals(f.AttributeValue, label)));

        private RenderTreeFrame[] ByLabel(int root, string label) => Elements(root).Single(e =>
            e.Body.TakeWhile(f => f.FrameType == RenderTreeFrameType.Attribute)
                .Any(f => f.AttributeName == "aria-label" && Equals(f.AttributeValue, label))).Body;

        public Task ClickByLabelAsync(int root, string label) =>
            DispatchEventAsync(Attribute(ByLabel(root, label), "onclick").AttributeEventHandlerId, null, new MouseEventArgs());

        public Task ArticleInputAsync(int root, string value)
        {
            var input = Elements(root).Single(e => e.Element.ElementName == "input" &&
                e.Body.TakeWhile(f => f.FrameType == RenderTreeFrameType.Attribute)
                    .Any(f => f.AttributeName == "data-article-value"));
            return DispatchEventAsync(Attribute(input.Body, "oninput").AttributeEventHandlerId, null, new ChangeEventArgs { Value = value });
        }

        public Task TypeByLabelAsync(int root, string label, string value) =>
            DispatchEventAsync(Attribute(ByLabel(root, label), "oninput").AttributeEventHandlerId, null, new ChangeEventArgs { Value = value });

        public Task ChangeByLabelAsync(int root, string label, object value) =>
            DispatchEventAsync(Attribute(ByLabel(root, label), "onchange").AttributeEventHandlerId, null, new ChangeEventArgs { Value = value });

        public Task InputAsync(int root, string label, string value)
        {
            var fieldLabel = Elements(root).Single(e => e.Element.ElementName == "label" &&
                e.Body.Any(f => MatchesText(f, label)));
            var id = Attribute(fieldLabel.Body, "for").AttributeValue;
            var input = Elements(root).Single(e => (e.Element.ElementName is "input" or "textarea") &&
                e.Body.TakeWhile(f => f.FrameType == RenderTreeFrameType.Attribute)
                    .Any(f => f.AttributeName == "id" && Equals(f.AttributeValue, id)));
            return DispatchEventAsync(Attribute(input.Body, "oninput").AttributeEventHandlerId, null, new ChangeEventArgs { Value = value });
        }
    }
}
#pragma warning restore BL0006
