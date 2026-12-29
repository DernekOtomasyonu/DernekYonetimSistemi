using Dernek.Business.Dtos;
using Dernek.Common.Enums;
using Dernek.Common.Constants;
using System.Security.Claims;
using Dernek.Common.Security;
using Dernek.Data.Persistence;
using Dernek.Data.Seed;
using Dernek.Domain.Entities;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace Dernek.Business.Services;

/// <summary>Uc ayri giris: PlatformAdmin / TenantAdmin (Dernek) / Member (Uye). Ortak dogrulama tek yerde.</summary>
public interface IAuthService
{
    Task<List<Tenant>> ListTenantsAsync(CancellationToken ct = default);
    Task<Tenant?> GetTenantBySlugAsync(string slug, CancellationToken ct = default);
    Task<AuthenticatedUser?> LoginPlatformAdminAsync(string email, string password, CancellationToken ct = default);
    Task<AuthenticatedUser?> LoginTenantAsync(Guid tenantId, string email, string password, UserRole expectedRole, CancellationToken ct = default);
    Task<AuthenticatedUser?> LocalExampleAsync(UserRole role, CancellationToken ct = default);
    Task<bool> SessionActiveAsync(ClaimsPrincipal principal, CancellationToken ct = default);
}

public sealed class AuthService : IAuthService
{
    private readonly DernekDbContext _db;
    private readonly bool _examples;
    public AuthService(DernekDbContext db, IHostEnvironment? environment = null, IConfiguration? configuration = null, IHttpContextAccessor? context = null)
    {
        _db = db;
        var http = context?.HttpContext;
        _examples = environment?.IsDevelopment() == true && configuration?.GetValue("Database:Seed", true) == true &&
            http?.Connection.RemoteIpAddress is { } ip && System.Net.IPAddress.IsLoopback(ip) &&
            http.Request.Host.Host is ("localhost" or "127.0.0.1" or "[::1]");
    }

    public async Task<AuthenticatedUser?> LocalExampleAsync(UserRole role, CancellationToken ct = default)
    {
        if (!_examples) return null;
        var code = role switch
        {
            UserRole.PlatformAdmin => "USR-ADMIN", UserRole.TenantAdmin => "USR-ASSOC-01",
            UserRole.Member => "USR-MEMBER-01", _ => null
        };
        if (code == null) return null;
        var user = await _db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.IsActive && u.Code == code &&
            u.Role == role && u.PasswordHash == DernekDbSeeder.DevelopmentOnly, ct);
        if (user == null) return null;
        if (role == UserRole.PlatformAdmin) return user.TenantId == null ? new(user, null) : null;
        var tenant = await _db.Tenants.AsNoTracking().SingleOrDefaultAsync(t => t.Id == user.TenantId &&
            t.Slug == "dernekotomasyonu" && t.Status == TenantStatus.Active, ct);
        if (tenant == null || (role == UserRole.Member &&
            !await PermissionPolicy.MemberAccount(_db, tenant.Id, user.Id).AnyAsync(ct))) return null;
        return new(user, tenant);
    }

    public async Task<bool> SessionActiveAsync(ClaimsPrincipal principal, CancellationToken ct = default)
    {
        if (principal.Identity?.IsAuthenticated != true ||
            !Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var actor) ||
            !Enum.TryParse<UserRole>(principal.FindFirstValue(ClaimTypes.Role), out var role)) return false;
        var impersonation = principal.FindFirstValue(AppClaims.ImpersonatingTenantId);
        var tenant = principal.FindFirstValue(AppClaims.TenantId);
        if (role == UserRole.PlatformAdmin)
        {
            if (tenant != null || !await _db.Users.AnyAsync(u => u.Id == actor && u.TenantId == null && u.IsActive && u.Role == role, ct)) return false;
            return impersonation == null || (Guid.TryParse(impersonation, out var target) &&
                await _db.Tenants.AnyAsync(t => t.Id == target && t.Status == TenantStatus.Active, ct));
        }
        if (impersonation != null || !Guid.TryParse(tenant, out var id)) return false;
        if (role == UserRole.Member)
            return Guid.TryParse(principal.FindFirstValue(AppClaims.MemberId), out var member) &&
                await PermissionPolicy.MemberAccount(_db, id, actor).AnyAsync(m => m.Id == member, ct);
        return role == UserRole.TenantAdmin && await _db.Users.AnyAsync(u => u.Id == actor && u.IsActive &&
            u.TenantId == id && u.Role == role && _db.Tenants.Any(t => t.Id == id && t.Status == TenantStatus.Active), ct);
    }

    public async Task<List<Tenant>> ListTenantsAsync(CancellationToken ct = default)
    {
        var db = _db;
        return await db.Tenants.Where(t => t.Status == TenantStatus.Active).OrderBy(t => t.Name).AsNoTracking().ToListAsync(ct);
    }

    public async Task<Tenant?> GetTenantBySlugAsync(string slug, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(slug)) return null;
        var db = _db;
        return await db.Tenants.AsNoTracking().FirstOrDefaultAsync(t => t.Slug == slug.ToLowerInvariant(), ct);
    }

    public async Task<AuthenticatedUser?> LoginPlatformAdminAsync(string email, string password, CancellationToken ct = default)
    {
        var db = _db;
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Email == email.Trim().ToLower() && u.Role == UserRole.PlatformAdmin && u.TenantId == null, ct);
        return user is { IsActive: true } && PasswordHasher.Verify(password, user.PasswordHash) ? new AuthenticatedUser(user, null) : null;
    }

    public async Task<AuthenticatedUser?> LoginTenantAsync(Guid tenantId, string email, string password, UserRole expectedRole, CancellationToken ct = default)
    {
        if (expectedRole is not (UserRole.TenantAdmin or UserRole.Member)) return null;
        var db = _db;
        var tenant = await db.Tenants.AsNoTracking().FirstOrDefaultAsync(t => t.Id == tenantId, ct);
        if (tenant is null || tenant.Status != TenantStatus.Active) return null;
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Email == email.Trim().ToLower() && u.TenantId == tenantId && u.Role == expectedRole, ct);
        if (user is not { IsActive: true }) return null;
        if (!PasswordHasher.Verify(password, user.PasswordHash)) return null;
        if (expectedRole == UserRole.Member && (user.MemberId is null || !await db.Members.IgnoreQueryFilters().AnyAsync(m => m.Id == user.MemberId && m.TenantId == tenantId && m.MembershipStatus == MembershipStatus.Active, ct))) return null;
        return new AuthenticatedUser(user, tenant);
    }
}
