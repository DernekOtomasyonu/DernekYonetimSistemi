using System.Security.Claims;
using Dernek.Business.Services;
using Dernek.Common.Constants;
using Dernek.Data.Tenancy;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;

namespace Dernek.Client.Services;

public sealed record PortalUserInfo(string Name, string? Email, string Role, Guid? UserId, Guid? TenantId, bool IsImpersonating, Guid? MemberId = null);

/// <summary>
/// Claim'lerden TenantContext + CurrentUserContext'i doldurur. Çözümleme sırası:
/// impersonation claim &gt; tenant claim &gt; subdomain ({slug}.host). PortalShell ve sayfalar bunu çağırır (DRY).
/// </summary>
public sealed class TenantContextInitializer : IDisposable
{
    private readonly AuthenticationStateProvider _authState;
    private readonly ITenantContext _tenant;
    private readonly ICurrentUserContext _currentUser;
    private readonly IAuthService _authService;
    private readonly NavigationManager _nav;
    private readonly object _stateLock = new();
    private int _stateVersion;

    public TenantContextInitializer(AuthenticationStateProvider authState, ITenantContext tenant, ICurrentUserContext currentUser, IAuthService authService, NavigationManager nav)
    {
        _authState = authState; _tenant = tenant; _currentUser = currentUser; _authService = authService; _nav = nav;
        _authState.AuthenticationStateChanged += OnAuthenticationStateChanged;
    }

    // Uzun süren yüklemeleri Blazor devresinin ortak DbContext ömründen ayır.
    public AsyncServiceScope OpenOperationScope(IServiceScopeFactory factory) => OpenScope(factory, platform: false);
    public AsyncServiceScope OpenPlatformScope(IServiceScopeFactory factory) => OpenScope(factory, platform: true);

    private AsyncServiceScope OpenScope(IServiceScopeFactory factory, bool platform)
    {
        lock (_stateLock)
        {
            if (_currentUser.UserId == null || (platform ? !_tenant.IsPlatformAdmin : _tenant.TenantId == null))
                throw new UnauthorizedAccessException();
            var scope = factory.CreateAsyncScope();
            scope.ServiceProvider.GetRequiredService<ITenantContext>()
                .Set(_tenant.TenantId, _tenant.TenantSlug, _tenant.TenantName, _tenant.IsPlatformAdmin);
            scope.ServiceProvider.GetRequiredService<ICurrentUserContext>()
                .Set(_currentUser.UserName, _currentUser.Email, _currentUser.UserId);
            return scope;
        }
    }

    private void OnAuthenticationStateChanged(Task<AuthenticationState> _)
    {
        lock (_stateLock)
        {
            _stateVersion++;
            ResetIdentity();
        }
    }

    // Null tenant is reserved for intentional unscoped system queries. Until a new
    // authenticated identity is resolved, an empty ID prevents stale or global access.
    private void ResetIdentity()
    {
        _tenant.Set(Guid.Empty, null, null);
        _currentUser.Set("Kullanıcı", null, null);
    }

    public void Dispose() => _authState.AuthenticationStateChanged -= OnAuthenticationStateChanged;

    public static string? SubdomainSlug(string? host)
    {
        if (string.IsNullOrWhiteSpace(host)) return null;
        var labels = host.Split(':')[0].Split('.');
        if (labels.Length < 2) return null;
        var first = labels[0].ToLowerInvariant();
        return first is "localhost" or "www" or "app" ? null : first;
    }

    public async Task<PortalUserInfo?> ApplyAsync(CancellationToken ct = default)
    {
        int version;
        lock (_stateLock) version = _stateVersion;
        var state = await _authState.GetAuthenticationStateAsync();
        var user = state.User;
        if (user.Identity?.IsAuthenticated != true)
        {
            lock (_stateLock) { if (version == _stateVersion) ResetIdentity(); }
            return null;
        }

        var name = user.Identity.Name ?? user.FindFirstValue(ClaimTypes.Email) ?? "Kullanıcı";
        var email = user.FindFirstValue(ClaimTypes.Email);
        Guid? userId = Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var uid) ? uid : null;
        var role = user.FindFirstValue(ClaimTypes.Role) ?? "";
        var isPlatform = role == AppRoles.PlatformAdmin;

        var impRaw = user.FindFirstValue(AppClaims.ImpersonatingTenantId);
        var tenantRaw = user.FindFirstValue(AppClaims.TenantId);
        var effectiveRaw = impRaw ?? tenantRaw;
        Guid? tenantId = Guid.TryParse(effectiveRaw, out var tid) ? tid : null;
        var slug = user.FindFirstValue(AppClaims.TenantSlug);
        var tenantName = user.FindFirstValue(AppClaims.TenantName);

        if (tenantId is null && !isPlatform)
        {
            var hostSlug = SubdomainSlug(new Uri(_nav.BaseUri).Host);
            if (hostSlug is not null)
            {
                var tenant = await _authService.GetTenantBySlugAsync(hostSlug, ct);
                if (tenant is not null) { tenantId = tenant.Id; slug = tenant.Slug; tenantName = tenant.Name; }
            }
        }

        lock (_stateLock)
        {
            if (version != _stateVersion) return null;
            if (tenantId is null && !isPlatform) { ResetIdentity(); return null; }
            _tenant.Set(tenantId, slug, tenantName, isPlatform);
            _currentUser.Set(name, email, userId);
        }
        Guid? memberId = Guid.TryParse(user.FindFirstValue(AppClaims.MemberId), out var mid) ? mid : null;
        return new PortalUserInfo(name, email, role, userId, tenantId, impRaw is not null, memberId);
    }
}
