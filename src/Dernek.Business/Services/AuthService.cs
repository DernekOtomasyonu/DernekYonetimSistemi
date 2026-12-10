using Dernek.Business.Dtos;
using Dernek.Common.Enums;
using Dernek.Common.Security;
using Dernek.Data.Persistence;
using Dernek.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Dernek.Business.Services;

/// <summary>Uc ayri giris: PlatformAdmin / TenantAdmin (Dernek) / Member (Uye). Ortak dogrulama tek yerde.</summary>
public interface IAuthService
{
    Task<List<Tenant>> ListTenantsAsync(CancellationToken ct = default);
    Task<Tenant?> GetTenantBySlugAsync(string slug, CancellationToken ct = default);
    Task<AuthenticatedUser?> LoginPlatformAdminAsync(string email, string password, CancellationToken ct = default);
    Task<AuthenticatedUser?> LoginTenantAsync(Guid tenantId, string email, string password, UserRole expectedRole, CancellationToken ct = default);
}

public sealed class AuthService : IAuthService
{
    private readonly DernekDbContext _db;
    public AuthService(DernekDbContext db) => _db = db;

    public async Task<List<Tenant>> ListTenantsAsync(CancellationToken ct = default)
    {
        var db = _db;
        return await db.Tenants.OrderBy(t => t.Name).AsNoTracking().ToListAsync(ct);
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
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Email == email.Trim().ToLower() && u.Role == UserRole.PlatformAdmin, ct);
        return user is { IsActive: true } && PasswordHasher.Verify(password, user.PasswordHash) ? new AuthenticatedUser(user, null) : null;
    }

    public async Task<AuthenticatedUser?> LoginTenantAsync(Guid tenantId, string email, string password, UserRole expectedRole, CancellationToken ct = default)
    {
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
