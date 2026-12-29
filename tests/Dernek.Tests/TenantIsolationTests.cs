using Dernek.Business.Services;
using Dernek.Common.Enums;
using Dernek.Common.Constants;
using System.Security.Claims;
using Dernek.Common.Security;
using Dernek.Data.Persistence;
using Dernek.Data.Tenancy;
using Dernek.Domain.Entities;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Dernek.Tests;

/// <summary>
/// Multitenant query filter + auth dogrulamasi (Sqlite in-memory; model provider-bagimsiz).
/// Ayni DbContext orneginde TenantContext degistirildiginde filtrenin guncel degeri okudugu da test edilir.
/// </summary>
public class TenantIsolationTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly Tenant _t1 = new() { Code = "ASSOC-01", Name = "DernekOtomasyonu", Slug = "dernekotomasyonu", City = "İstanbul" };
    private readonly Tenant _t2 = new() { Code = "ASSOC-02", Name = "Anadolu", Slug = "anadolu", City = "Ankara" };

    public TenantIsolationTests()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        _connection.Open();
        using var db = CreateContext(new TenantContext());
        db.Database.EnsureCreated();
        db.Tenants.AddRange(_t1, _t2);
        db.Members.AddRange(
            new Member { TenantId = _t1.Id, Code = "UYE-1", FullName = "DernekOtomasyonu Üyesi", Email = "a@dernekotomasyonu.org" },
            new Member { TenantId = _t1.Id, Code = "UYE-2", FullName = "DernekOtomasyonu Üyesi 2", Email = "b@dernekotomasyonu.org" },
            new Member { TenantId = _t2.Id, Code = "UYE-1", FullName = "Anadolu Üyesi", Email = "a@anadolu.org" });
        db.Users.AddRange(
            new AppUser { Code = "USR-1", Email = "admin@dernekotomasyonu.org", PasswordHash = PasswordHasher.Hash("sifre1"), FullName = "DernekOtomasyonu Admin", Role = UserRole.TenantAdmin, TenantId = _t1.Id },
            new AppUser { Code = "USR-2", Email = "super@dernekotomasyonu.org", PasswordHash = PasswordHasher.Hash("sifre2"), FullName = "Süper", Role = UserRole.PlatformAdmin, TenantId = null });
        db.SaveChanges();
    }

    private DernekDbContext CreateContext(ITenantContext tenantContext)
    {
        var options = new DbContextOptionsBuilder<DernekDbContext>()
            .UseSqlite(_connection)
            .Options;
        return new DernekDbContext(options, tenantContext);
    }

    [Fact]
    public async Task TenantContext_FiltersMembersPerTenant()
    {
        var ctx1 = new TenantContext(); ctx1.Set(_t1.Id, "dernekotomasyonu", "DernekOtomasyonu");
        using var db1 = CreateContext(ctx1);
        var m1 = await db1.Members.AsNoTracking().ToListAsync();
        Assert.Equal(2, m1.Count);
        Assert.All(m1, m => Assert.Equal(_t1.Id, m.TenantId));

        var ctx2 = new TenantContext(); ctx2.Set(_t2.Id, "anadolu", "Anadolu");
        using var db2 = CreateContext(ctx2);
        var m2 = await db2.Members.AsNoTracking().ToListAsync();
        Assert.Single(m2);
        Assert.Equal(_t2.Id, m2[0].TenantId);
    }

    [Fact]
    public async Task PlatformAdmin_NullTenant_SeesAll()
    {
        using var db = CreateContext(new TenantContext());
        Assert.Equal(3, await db.Members.AsNoTracking().CountAsync());
    }

    [Fact]
    public async Task SameContext_TenantSwitch_ChangesFilter()
    {
        var ctx = new TenantContext(); ctx.Set(_t1.Id, "dernekotomasyonu", "DernekOtomasyonu");
        using var db = CreateContext(ctx);
        Assert.Equal(2, await db.Members.AsNoTracking().CountAsync());

        ctx.Set(_t2.Id, "anadolu", "Anadolu");
        Assert.Equal(1, await db.Members.AsNoTracking().CountAsync());
    }

    [Fact]
    public async Task AuthService_TenantLogin_WrongTenantFails()
    {
        var ctx = new TenantContext();
        using var db = CreateContext(ctx);
        var auth = new AuthService(db);

        Assert.NotNull(await auth.LoginTenantAsync(_t1.Id, "admin@dernekotomasyonu.org", "sifre1", UserRole.TenantAdmin));
        Assert.Null(await auth.LoginTenantAsync(_t2.Id, "admin@dernekotomasyonu.org", "sifre1", UserRole.TenantAdmin));
        Assert.Null(await auth.LoginTenantAsync(_t1.Id, "admin@dernekotomasyonu.org", "yanlis", UserRole.TenantAdmin));
        Assert.NotNull(await auth.LoginPlatformAdminAsync("super@dernekotomasyonu.org", "sifre2"));
        Assert.Null(await auth.LoginPlatformAdminAsync("admin@dernekotomasyonu.org", "sifre1"));
    }

    [Fact]
    public async Task SessionRequiresCurrentRoleAndActiveOrganization()
    {
        using var db = CreateContext(new TenantContext());
        var auth = new AuthService(db);
        var admin = await db.Users.SingleAsync(u => u.Role == UserRole.TenantAdmin);
        var principal = new ClaimsPrincipal(new ClaimsIdentity([
            new Claim(ClaimTypes.NameIdentifier, admin.Id.ToString()),
            new Claim(ClaimTypes.Role, UserRole.TenantAdmin.ToString()),
            new Claim(AppClaims.TenantId, _t1.Id.ToString())], "portal"));
        Assert.True(await auth.SessionActiveAsync(principal));
        await db.Tenants.Where(t => t.Id == _t1.Id).ExecuteUpdateAsync(s => s.SetProperty(t => t.Status, TenantStatus.UnderReview));
        Assert.False(await auth.SessionActiveAsync(principal));
        Assert.DoesNotContain(await auth.ListTenantsAsync(), t => t.Id == _t1.Id);
        await db.Tenants.Where(t => t.Id == _t1.Id).ExecuteUpdateAsync(s => s.SetProperty(t => t.Status, TenantStatus.Active));
        await db.Users.Where(u => u.Id == admin.Id).ExecuteUpdateAsync(s => s.SetProperty(u => u.IsActive, false));
        Assert.False(await auth.SessionActiveAsync(principal));
        Assert.Null(await auth.LocalExampleAsync(UserRole.PlatformAdmin));
    }

    public void Dispose() => _connection.Dispose();
}
