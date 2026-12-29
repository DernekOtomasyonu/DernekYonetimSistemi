using Dernek.Common.Enums;

namespace Dernek.Domain.Entities;

/// <summary>Kiracinin kendisi = bir Dernek/Vakıf (Merchant). Slug: subdomain/tenant secimi icin (dernekotomasyonu.org.tr yerine {slug}.domain).</summary>
public class Tenant : BaseEntity
{
    public string Name { get; set; } = "";
    public string LegalTitle { get; set; } = "";
    public string Slug { get; set; } = "";
    public string DerbisCode { get; set; } = "";
    public string TaxId { get; set; } = "";
    public string City { get; set; } = "";
    public string President { get; set; } = "";
    // Public organization profile. Slug and licensing are managed separately.
    public string District { get; set; } = "";
    public string Country { get; set; } = "";
    public string Address { get; set; } = "";
    public string PostalCode { get; set; } = "";
    public string ContactEmail { get; set; } = "";
    public string ContactPhone { get; set; } = "";
    public string Description { get; set; } = "";
    public string WebsiteUrl { get; set; } = "";
    public string FacebookUrl { get; set; } = "";
    public string InstagramUrl { get; set; } = "";
    public string XUrl { get; set; } = "";
    public string LinkedInUrl { get; set; } = "";
    public string YouTubeUrl { get; set; } = "";
    public string TikTokUrl { get; set; } = "";
    public string ResearchCaveUrl { get; set; } = "";
    public string? DonationAmountPresets { get; set; }
    public string? DocumentPrintTemplates { get; set; }
    public string WhatsAppNumber { get; set; } = "";
    public TenantPlan Plan { get; set; } = TenantPlan.StandardNonprofit;
    public TenantStatus Status { get; set; } = TenantStatus.Active;
    public CurrencyCode FunctionalCurrency { get; set; } = CurrencyCode.TRY;
    public DateTime? LastSyncUtc { get; set; }
}

/// <summary>
/// Uc parcanin kullanici hesabi. PlatformAdmin icin TenantId null (cross-tenant).
/// TenantAdmin ve Member icin TenantId zorunlu.
/// </summary>
public class AppUser : BaseEntity
{
    public Guid? TenantId { get; set; }
    public string Email { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public string FullName { get; set; } = "";
    public UserRole Role { get; set; }
    /// <summary>Member rolunde bagli Member kaydi.</summary>
    public Guid? MemberId { get; set; }
    public bool IsActive { get; set; } = true;
}
