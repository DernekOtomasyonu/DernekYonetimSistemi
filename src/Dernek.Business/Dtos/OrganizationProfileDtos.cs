namespace Dernek.Business.Dtos;

/// <summary>Derneğin düzenlenebilir kurumsal bilgileri. Lisans, kimlik ve slug bu DTO'ya dahil değildir.</summary>
public sealed class OrganizationDetailsDto
{
    public string Name { get; set; } = "";
    public string LegalTitle { get; set; } = "";
    public string President { get; set; } = "";
    public string DerbisCode { get; set; } = "";
    public string TaxId { get; set; } = "";
    public string City { get; set; } = "";
    public string District { get; set; } = "";
    public string Country { get; set; } = "";
    public string Address { get; set; } = "";
    public string PostalCode { get; set; } = "";
    public string ContactEmail { get; set; } = "";
    public string ContactPhone { get; set; } = "";
    public string Description { get; set; } = "";
}

public sealed class OrganizationSocialProfilesDto
{
    public string WebsiteUrl { get; set; } = "";
    public string FacebookUrl { get; set; } = "";
    public string InstagramUrl { get; set; } = "";
    public string XUrl { get; set; } = "";
    public string LinkedInUrl { get; set; } = "";
    public string YouTubeUrl { get; set; } = "";
    public string TikTokUrl { get; set; } = "";
    public string ResearchCaveUrl { get; set; } = "";
    public string WhatsAppNumber { get; set; } = "";
}

public sealed record OrganizationProfileDto(string Slug, OrganizationDetailsDto Details, OrganizationSocialProfilesDto Social);
