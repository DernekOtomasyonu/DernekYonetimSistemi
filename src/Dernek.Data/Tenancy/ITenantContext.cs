namespace Dernek.Data.Tenancy;

/// <summary>
/// Aktif kiracı baglami. Cozumleme sirasi (Web katmani doldurur):
/// 1) Cookie claim tenant_id (giris/impersonation) 2) Subdomain ({slug}.domain) 3) X-Tenant-Slug header.
/// TenantId null =&gt; PlatformAdmin (tum kiracilar) veya henuz cozumlenmemis (login akisi IgnoreQueryFilters kullanir).
/// </summary>
public interface ITenantContext
{
    Guid? TenantId { get; }
    string? TenantSlug { get; }
    string? TenantName { get; }
    bool IsPlatformAdmin { get; }
    void Set(Guid? tenantId, string? slug, string? name, bool isPlatformAdmin = false);
    void Clear();
}

/// <summary>Scope bazli basit uygulama. Blazor circuit ve HTTP request scope'unda ayri ornek yasar.</summary>
public sealed class TenantContext : ITenantContext
{
    public Guid? TenantId { get; private set; }
    public string? TenantSlug { get; private set; }
    public string? TenantName { get; private set; }
    public bool IsPlatformAdmin { get; private set; }

    public void Set(Guid? tenantId, string? slug, string? name, bool isPlatformAdmin = false)
    {
        TenantId = tenantId; TenantSlug = slug; TenantName = name; IsPlatformAdmin = isPlatformAdmin;
    }

    public void Clear() => Set(null, null, null);
}
