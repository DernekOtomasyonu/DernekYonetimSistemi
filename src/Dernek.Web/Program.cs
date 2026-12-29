using Dernek.Web;
using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Http.Features;
using Dernek.Business;
using Dernek.Business.Services;
using Dernek.Business.Dtos;
using Dernek.Client.Services;
using Dernek.Common.Constants;
using Dernek.Common.Enums;
using Dernek.Data.Persistence;
using Dernek.Data.Seed;
using Dernek.Data.Tenancy;
using Dernek.Persistence.PostgreSql;
using Dernek.Web.Components;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents()
    .AddHubOptions(options => options.MaximumReceiveMessageSize = 256 * 1024);
builder.Services.AddHttpContextAccessor();
builder.Services.AddAuthorization();
builder.Services.AddCascadingAuthenticationState();
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(opt =>
    {
        opt.Cookie.Name = "DernekOtomasyonu.Auth";
        if (!builder.Environment.IsDevelopment()) opt.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        opt.Events.OnValidatePrincipal = async context =>
        {
            var http = context.HttpContext;
            if (context.Principal == null || !await http.RequestServices.GetRequiredService<IAuthService>()
                .SessionActiveAsync(context.Principal, http.RequestAborted))
            {
                context.RejectPrincipal();
                await http.SignOutAsync();
            }
        };
        opt.LoginPath = AppRoutes.AssociationLogin;
        opt.AccessDeniedPath = AppRoutes.AssociationLogin;
        opt.ExpireTimeSpan = TimeSpan.FromHours(8);
        opt.SlidingExpiration = true;
        // Kampanya API sözleşmesinde tarayıcı yönlendirmesi değil HTTP durum kodu döndür.
        var defaultLoginRedirect = opt.Events.OnRedirectToLogin;
        var defaultDeniedRedirect = opt.Events.OnRedirectToAccessDenied;
        opt.Events.OnRedirectToLogin = context =>
        {
            if (context.Request.Path.StartsWithSegments("/api/v1"))
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            else return defaultLoginRedirect(context);
            return Task.CompletedTask;
        };
        opt.Events.OnRedirectToAccessDenied = context =>
        {
            if (context.Request.Path.StartsWithSegments("/api/v1"))
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
            else return defaultDeniedRedirect(context);
            return Task.CompletedTask;
        };
    });
builder.Services.AddAntiforgery();
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = 429;
    options.AddPolicy("portal-login", context => RateLimitPartition.GetFixedWindowLimiter(context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 30, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("telegram-field", context => RateLimitPartition.GetFixedWindowLimiter(context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 240, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("donor-access", context => RateLimitPartition.GetFixedWindowLimiter(context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 8, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("telegram-upload", context => RateLimitPartition.GetFixedWindowLimiter(context.Connection.RemoteIpAddress?.ToString() ?? "unknown", _ => new FixedWindowRateLimiterOptions { PermitLimit = 8, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
});
builder.Services.AddScoped<ITenantContext, TenantContext>();
builder.Services.AddScoped<TenantContextInitializer>();
builder.Services.AddDernekBusiness();

// PostgreSQL is the sole database provider. Reject any stale alternative configuration.
var provider = builder.Configuration["Database:Provider"];
if (provider is not null && !string.Equals(provider, DatabaseProviders.PostgreSql, StringComparison.OrdinalIgnoreCase))
    throw new InvalidOperationException("Yalnız PostgreSQL desteklenir. Database:Provider ayarını kaldırın veya PostgreSql olarak düzenleyin.");
builder.Services.AddDernekPostgreSql(builder.Configuration);

builder.Services.AddHostedService<FieldNotificationWorker>();
builder.Services.AddHostedService<FieldMediaWorker>();
var app = builder.Build();

// Development may initialize a disposable database. Production must never seed demo accounts.
try
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<DernekDbContext>();
    var development = app.Environment.IsDevelopment();
    var seed = builder.Configuration.GetValue<bool>("Database:Seed", development);
    if (seed && !development)
        throw new InvalidOperationException("Demo verisi yalnız Development ortamında yüklenebilir.");
    if (builder.Configuration.GetValue<bool>("Database:AutoMigrate", development))
        await db.Database.MigrateAsync();
    else if (!development)
    {
        if (!await db.Database.CanConnectAsync())
            throw new InvalidOperationException("PostgreSQL veritabanına bağlanılamadı.");
        if ((await db.Database.GetPendingMigrationsAsync()).Any())
            throw new InvalidOperationException("PostgreSQL migration işlemleri tamamlanmadan uygulama başlatılamaz.");
    }
    if (!development && await DernekDbSeeder.ContainsDemoAccountsAsync(db))
        throw new InvalidOperationException("Örnek hesap içeren veritabanı geliştirme dışında başlatılamaz.");
    await AddressDirectorySeeder.ApplyAsync(db);
    if (seed) await DernekDbSeeder.SeedIfEmptyAsync(db);
    var bootstrapToken = builder.Configuration["Telegram:BootstrapToken"];
    if (!string.IsNullOrWhiteSpace(bootstrapToken))
    {
        var telegram = scope.ServiceProvider.GetRequiredService<TelegramService>();
        try { await telegram.BootstrapAsync(builder.Configuration["Telegram:BootstrapTenant"] ?? "dernekotomasyonu", bootstrapToken, builder.Configuration["Telegram:MiniAppUrl"] ?? ""); }
        catch (Exception) { app.Logger.LogWarning("Telegram ilk kurulum tamamlanamadı; bot ayarlarını kontrol ediniz."); }
    }
}
catch (Exception ex) when (app.Environment.IsDevelopment())
{
    app.Logger.LogWarning(ex, "Veritabani hazirligi atlandi (provider/baglanti kontrol edin).");
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/error", createScopeForErrors: true);
    app.UseHsts();
}
app.UseWhen(context => !context.Request.Path.StartsWithSegments("/api/v1") && !context.Request.Path.StartsWithSegments("/telegram") &&
    !context.Request.Path.StartsWithSegments("/auth") && !context.Request.Path.StartsWithSegments("/health"),
    branch => branch.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true));
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();
app.UseAntiforgery();

// Bu kontrol hiçbir hesap, dernek veya bağlantı bilgisini dışarı vermez.
app.MapGet("/health/ready", async (HttpContext http, DernekDbContext db, CancellationToken ct) =>
{
    http.Response.Headers.CacheControl = "no-store";
    try
    {
        if (await db.Users.AnyAsync(u => u.IsActive && u.Role == UserRole.PlatformAdmin && u.TenantId == null, ct) &&
            await db.Users.AnyAsync(u => u.IsActive && u.Role == UserRole.TenantAdmin &&
                db.Tenants.Any(t => t.Id == u.TenantId && t.Status == TenantStatus.Active), ct))
            return Results.NoContent();
    }
    catch (Exception) when (!ct.IsCancellationRequested) { }
    return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
}).AllowAnonymous();

// Tenant cozumu (HTTP tarafi): subdomain {slug}.host veya X-Tenant-Slug header.
// Blazor circuit tarafinda ayni cozumu TenantContextInitializer claim/subdomain'den yapar.
app.Use(async (ctx, next) =>
{
    var slug = TenantContextInitializer.SubdomainSlug(ctx.Request.Host.Value)
        ?? ctx.Request.Headers["X-Tenant-Slug"].FirstOrDefault();
    if (!string.IsNullOrWhiteSpace(slug)) ctx.Items["TenantSlug"] = slug;
    await next();
});

app.MapCampaignOperations();
app.MapFieldOperations();
app.MapDonorActivity();
app.MapDonationForms();
app.MapDonors();
app.MapCampaignOrders();
app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode()
    .AddAdditionalAssemblies(typeof(TenantContextInitializer).Assembly);

// Telegram Mini App: public HTML, signed Telegram initData required for every upload.
app.MapGet("/telegram/{slug}", async (string slug, DernekDbContext db, IWebHostEnvironment env, CancellationToken ct) =>
{
    var active = await db.Tenants.AnyAsync(t => t.Slug == slug && t.Status == TenantStatus.Active && db.TelegramSettings.Any(s => s.TenantId == t.Id && s.Enabled), ct);
    if (!active) return Results.NotFound();
    return Results.File(Path.Combine(env.WebRootPath, "telegram", "miniapp.html"), "text/html; charset=utf-8");
});
app.MapPost("/telegram/{slug}/upload", async (string slug, HttpContext ctx, TelegramService service, CancellationToken ct) =>
{
    try
    {
        var identity = await service.AuthenticateUploadAsync(slug, ctx.Request.Headers["X-Telegram-Init-Data"].ToString(), ct);
        if (ctx.Request.ContentLength is > TelegramService.MaxVideoBytes) return Results.Json(new { error = "Video en fazla 50 MB olabilir." }, statusCode: 413);
        var max = ctx.Features.Get<IHttpMaxRequestBodySizeFeature>(); if (max is { IsReadOnly: false }) max.MaxRequestBodySize = TelegramService.MaxVideoBytes;
        using var buffer = new MemoryStream();
        var bytes = new byte[65536];
        int read;
        while ((read = await ctx.Request.Body.ReadAsync(bytes.AsMemory(), ct)) > 0)
        {
            if (buffer.Length + read > TelegramService.MaxVideoBytes) return Results.Json(new { error = "Video en fazla 50 MB olabilir." }, statusCode: 413);
            await buffer.WriteAsync(bytes.AsMemory(0, read), ct);
        }
        var filename = Uri.UnescapeDataString(ctx.Request.Headers["X-Video-Name"].ToString());
        var description = Uri.UnescapeDataString(ctx.Request.Headers["X-Video-Description"].ToString());
        var id = await service.StoreVideoAsync(identity.TenantId, identity.Identity, filename, buffer.ToArray(), description, ct);
        return Results.Ok(new { id });
    }
    catch (UnauthorizedAccessException) { return Results.Json(new { error = "Telegram oturumu geçersiz veya süresi dolmuş." }, statusCode: 401); }
    catch (InvalidOperationException) { return Results.Json(new { error = "Video veya açıklama geçersiz. MP4/WebM, en fazla 50 MB." }, statusCode: 400); }
    catch (DbUpdateException) { return Results.Json(new { error = "Kayıt işlemi tamamlanamadı, tekrar deneyiniz." }, statusCode: 409); }
}).DisableAntiforgery().RequireRateLimiting("telegram-upload");
app.MapGet("/association/telegram/videos/{videoId:guid}", async (Guid videoId, HttpContext ctx, ITenantContext tc, ICurrentUserContext current, TelegramService service, CancellationToken ct) =>
{
    var claim=ctx.User.IsInRole(AppRoles.PlatformAdmin)?ctx.User.FindFirstValue(AppClaims.ImpersonatingTenantId):ctx.User.FindFirstValue(AppClaims.TenantId);
    if(!Guid.TryParse(claim,out var id)||!Guid.TryParse(ctx.User.FindFirstValue(ClaimTypes.NameIdentifier),out var actor))return Results.NotFound();
    tc.Set(id,null,null,ctx.User.IsInRole(AppRoles.PlatformAdmin)); current.Set(ctx.User.Identity?.Name??"Yönetici",null,actor);
    try {
        var video=await service.GetVideoAsync(videoId,ct);
        if(video==null)return Results.NotFound();
        ctx.Response.Headers["Cache-Control"]="private, no-store";ctx.Response.Headers["X-Content-Type-Options"]="nosniff";
        return Results.File(video.Content,video.ContentType,enableRangeProcessing:true);
    } catch(UnauthorizedAccessException){return Results.NotFound();}
}).RequireAuthorization(new Microsoft.AspNetCore.Authorization.AuthorizeAttribute { Roles=AppRoles.TenantAdmin+","+AppRoles.PlatformAdmin });

// Team photos are private to the effective association; no public filesystem path.
app.MapGet("/association/team/photos/{staffId:guid}", async (Guid staffId, HttpContext ctx, ITenantContext tc, ICurrentUserContext current, ITeamService team, CancellationToken ct) =>
{
    var tenantClaim = ctx.User.IsInRole(AppRoles.PlatformAdmin)
        ? ctx.User.FindFirstValue(AppClaims.ImpersonatingTenantId)
        : ctx.User.FindFirstValue(AppClaims.TenantId);
    if (!Guid.TryParse(tenantClaim, out var tenantId) ||
        !Guid.TryParse(ctx.User.FindFirstValue(ClaimTypes.NameIdentifier), out var actor)) return Results.NotFound();
    tc.Set(tenantId, null, null, ctx.User.IsInRole(AppRoles.PlatformAdmin));
    current.Set(ctx.User.Identity?.Name ?? "Yönetici", null, actor);
    (byte[] Data, string ContentType)? photo;
    try { photo = await team.GetPhotoAsync(staffId, ct); }
    catch (UnauthorizedAccessException) { return Results.NotFound(); }
    if (photo is null) return Results.NotFound();
    ctx.Response.Headers["Cache-Control"] = "private, no-store";
    ctx.Response.Headers["X-Content-Type-Options"] = "nosniff";
    return Results.File(photo.Value.Data, photo.Value.ContentType);
}).RequireAuthorization(new Microsoft.AspNetCore.Authorization.AuthorizeAttribute { Roles = AppRoles.TenantAdmin + "," + AppRoles.PlatformAdmin });

// Private profile images: available only to the authenticated owner.
app.MapGet("/member/profile/images/{memberId:guid}/{kind}", async (Guid memberId, string kind, HttpContext ctx, ITenantContext tc, ICurrentUserContext current, MemberImageService service, CancellationToken ct) =>
{
    if (!Guid.TryParse(ctx.User.FindFirstValue(AppClaims.TenantId), out var tenantId) ||
        !Guid.TryParse(ctx.User.FindFirstValue(ClaimTypes.NameIdentifier), out var actor) ||
        !Enum.TryParse<Dernek.Domain.Entities.MemberImageKind>(kind, true, out var imageKind) || !Enum.IsDefined(imageKind))
        return Results.NotFound();
    tc.Set(tenantId, null, null); current.Set(ctx.User.Identity?.Name ?? "Üye", null, actor);
    try
    {
        var file = await service.ReadAsync(memberId, imageKind, ct);
        if(file is null || file.ContentType is not ("image/jpeg" or "image/png" or "image/webp")) return Results.NotFound();
        ctx.Response.Headers.CacheControl = "private, no-store";
        ctx.Response.Headers["X-Content-Type-Options"] = "nosniff";
        return Results.File(file.Content, file.ContentType);
    }
    catch (UnauthorizedAccessException) { return Results.NotFound(); }
}).RequireAuthorization(p => p.RequireRole(AppRoles.Member));

// ---------- Uc ayri giris endpoint'i ----------
static async Task<bool> ValidFormAsync(HttpContext ctx)
{
    ctx.Response.Headers.CacheControl = "no-store";
    if (ctx.Request.HasFormContentType && await ctx.RequestServices.GetRequiredService<IAntiforgery>().IsRequestValidAsync(ctx))
        return true;
    ctx.Response.StatusCode = StatusCodes.Status400BadRequest;
    await ctx.Response.WriteAsync("Form doğrulanamadı. Sayfayı yenileyip tekrar deneyin.", ctx.RequestAborted);
    return false;
}

async Task HandleLogin(HttpContext ctx, UserRole expected, string okPath, string failPath)
{
    if (!await ValidFormAsync(ctx)) return;
    var form = ctx.Request.HasFormContentType ? await ctx.Request.ReadFormAsync() : null;
    if (expected == UserRole.Member && form?["destination"].ToString() == "member-aid") okPath = failPath = "/member/aid";
    var email = form?["email"].ToString() ?? "";
    var password = form?["password"].ToString() ?? "";
    var auth = ctx.RequestServices.GetRequiredService<IAuthService>();

    AuthenticatedUser? result;
    if (form?["localExample"].ToString() == "1")
    {
        result = await auth.LocalExampleAsync(expected, ctx.RequestAborted);
    }
    else if (expected == UserRole.PlatformAdmin)
    {
        result = await auth.LoginPlatformAdminAsync(email, password);
    }
    else
    {
        Guid? tenantId = Guid.TryParse(form?["tenantId"].ToString(), out var tid) ? tid : null;
        if (tenantId is null && ctx.Items.TryGetValue("TenantSlug", out var slugObj) && slugObj is string slug)
        {
            var t = await auth.GetTenantBySlugAsync(slug);
            tenantId = t?.Id;
        }
        result = tenantId.HasValue ? await auth.LoginTenantAsync(tenantId.Value, email, password, expected) : null;
    }

    if (result is null) { ctx.Response.Redirect($"{failPath}?error=1"); return; }

    var claims = new List<Claim>
    {
        new(ClaimTypes.NameIdentifier, result.User.Id.ToString()),
        new(ClaimTypes.Name, result.User.FullName),
        new(ClaimTypes.Email, result.User.Email),
        new(ClaimTypes.Role, result.User.Role.ToString())
    };
    if (result.Tenant is not null)
    {
        claims.Add(new Claim(AppClaims.TenantId, result.Tenant.Id.ToString()));
        claims.Add(new Claim(AppClaims.TenantSlug, result.Tenant.Slug));
        claims.Add(new Claim(AppClaims.TenantName, result.Tenant.Name));
    }
    if (result.User.MemberId.HasValue)
        claims.Add(new Claim(AppClaims.MemberId, result.User.MemberId.Value.ToString()));

    var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme, ClaimTypes.Name, ClaimTypes.Role);
    await ctx.SignInAsync(new ClaimsPrincipal(identity));
    ctx.Response.Redirect(okPath);
}

app.MapPost(AppRoutes.AuthAdminLogin, (HttpContext ctx) => HandleLogin(ctx, UserRole.PlatformAdmin, AppRoutes.AdminHome, AppRoutes.AdminLogin)).RequireRateLimiting("portal-login");
app.MapPost(AppRoutes.AuthAssociationLogin, (HttpContext ctx) => HandleLogin(ctx, UserRole.TenantAdmin, AppRoutes.AssociationHome, AppRoutes.AssociationLogin)).RequireRateLimiting("portal-login");
app.MapPost(AppRoutes.AuthMemberLogin, (HttpContext ctx) => HandleLogin(ctx, UserRole.Member, AppRoutes.MemberHome, AppRoutes.MemberLogin)).RequireRateLimiting("portal-login");

app.MapPost(AppRoutes.AuthLogout, async (HttpContext ctx) =>
{
    if (!await ValidFormAsync(ctx)) return;
    await ctx.SignOutAsync();
    ctx.Response.Redirect("/");
});

// PlatformAdmin -> kiracı impersonation (claim: imp_tenant_id). Dernek portalinda "Admin'e don" ile cikar.
app.MapPost("/auth/admin-enter-tenant/{tenantId:guid}", async (HttpContext ctx, Guid tenantId) =>
{
    var db = ctx.RequestServices.GetRequiredService<DernekDbContext>();
    if (!ctx.User.IsInRole(AppRoles.PlatformAdmin) ||
        !Guid.TryParse(ctx.User.FindFirstValue(ClaimTypes.NameIdentifier), out var actor) ||
        !await db.Users.AnyAsync(u => u.Id == actor && u.Role == UserRole.PlatformAdmin && u.IsActive, ctx.RequestAborted))
    {
        ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
        return;
    }
    if (!await ValidFormAsync(ctx)) return;
    var tenant = await db.Tenants.AsNoTracking().SingleOrDefaultAsync(t => t.Id == tenantId && t.Status == TenantStatus.Active, ctx.RequestAborted);
    if (tenant is null) { ctx.Response.StatusCode = StatusCodes.Status404NotFound; return; }
    var destination = AppRoutes.AssociationHome;
    if (ctx.Request.Query.TryGetValue("payment", out var requested))
    {
        if (!Guid.TryParse(requested, out var payment) || !await db.CashflowEntries.IgnoreQueryFilters().AnyAsync(c =>
                c.Id == payment && c.TenantId == tenantId && c.Status == MovementStatus.Pending, ctx.RequestAborted))
        {
            ctx.Response.Redirect(AppRoutes.AdminMovements);
            return;
        }
        destination = $"{AppRoutes.AssociationModulePath("dues-cashflow")}?payment={payment}";
    }

    var claims = ctx.User.Claims.Where(c => c.Type is not (AppClaims.TenantId or AppClaims.TenantSlug or AppClaims.TenantName or AppClaims.ImpersonatingTenantId)).ToList();
    claims.Add(new Claim(AppClaims.ImpersonatingTenantId, tenant.Id.ToString()));
    claims.Add(new Claim(AppClaims.TenantSlug, tenant.Slug));
    claims.Add(new Claim(AppClaims.TenantName, tenant.Name));
    var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme, ClaimTypes.Name, ClaimTypes.Role);
    await ctx.SignInAsync(new ClaimsPrincipal(identity));
    ctx.Response.Redirect(destination);
});

app.MapPost("/auth/exit-impersonation", async (HttpContext ctx) =>
{
    if (!ctx.User.IsInRole(AppRoles.PlatformAdmin)) { ctx.Response.Redirect("/"); return; }
    if (!await ValidFormAsync(ctx)) return;
    var claims = ctx.User.Claims.Where(c => c.Type is not (AppClaims.TenantId or AppClaims.TenantSlug or AppClaims.TenantName or AppClaims.ImpersonatingTenantId)).ToList();
    var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme, ClaimTypes.Name, ClaimTypes.Role);
    await ctx.SignInAsync(new ClaimsPrincipal(identity));
    ctx.Response.Redirect(AppRoutes.AdminHome);
});

app.Run();
