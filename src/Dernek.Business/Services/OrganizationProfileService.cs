using System.Net.Mail;
using Dernek.Business.Dtos;
using Dernek.Data.Persistence;
using Dernek.Data.Tenancy;
using Dernek.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Dernek.Business.Services;

public sealed record DonationPresets(string? Version, decimal[] Amounts)
{
    public static decimal[] Parse(string? stored) => stored == null ? [100m, 250m, 500m, 1000m] : System.Text.Json.JsonSerializer.Deserialize<decimal[]>(stored)!;
}

public interface IOrganizationProfileService
{
    Task<DonationPresets> GetDonationPresetsAsync(CancellationToken ct = default);
    Task SaveDonationPresetsAsync(string? version, decimal[] amounts, CancellationToken ct = default);
    Task<OrganizationProfileDto> GetAsync(CancellationToken ct = default);
    Task SaveDetailsAsync(OrganizationDetailsDto details, CancellationToken ct = default);
    Task SaveInstitutionAsync(OrganizationDetailsDto details, CancellationToken ct = default);
    Task SaveSocialAsync(OrganizationSocialProfilesDto social, CancellationToken ct = default);
    Task SaveContactAsync(string email, string phone, OrganizationSocialProfilesDto social, CancellationToken ct = default);
}

public sealed class OrganizationProfileService(DernekDbContext db, ITenantContext tenantContext, ICurrentUserContext user) : IOrganizationProfileService
{
    private async Task<Guid> AuthorizeAsync(CancellationToken ct) =>
        (await PermissionPolicy.ScopeAsync(db, tenantContext, user, PermissionArea.AccessManagement, ct)).Tenant;

    public async Task<DonationPresets> GetDonationPresetsAsync(CancellationToken ct = default)
    {
        var (id, _) = await PermissionPolicy.FinanceScopeAsync(db, tenantContext, user, ct);
        var stored = await db.Tenants.Where(t => t.Id == id).Select(t => t.DonationAmountPresets).SingleAsync(ct);
        return new(stored, DonationPresets.Parse(stored));
    }

    public async Task SaveDonationPresetsAsync(string? version, decimal[] amounts, CancellationToken ct = default)
    {
        var (id, _) = await PermissionPolicy.FinanceScopeAsync(db, tenantContext, user, ct);
        if (amounts.Any(x => x <= 0 || decimal.Round(x, 2) != x) || amounts.Distinct().Count() != amounts.Length)
            throw new InvalidOperationException("Birbirinden farklı, pozitif ve en fazla iki ondalıklı tutarlar girin.");
        var stored = System.Text.Json.JsonSerializer.Serialize(amounts);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (await db.Tenants.Where(t => t.Id == id && t.DonationAmountPresets == version)
            .ExecuteUpdateAsync(set => set.SetProperty(t => t.DonationAmountPresets, stored), ct) == 0)
            throw new InvalidOperationException("Tutarlar başka bir oturumda değişti. Sayfayı yenileyin.");
        AuditHelper.Append(db, tenantContext, user, "Hazır bağış tutarları güncellendi", "Ayarlar");
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    public async Task<OrganizationProfileDto> GetAsync(CancellationToken ct = default)
    {
        var id = await AuthorizeAsync(ct);
        var tenant = await db.Tenants.AsNoTracking().SingleOrDefaultAsync(t => t.Id == id, ct)
            ?? throw new InvalidOperationException("Dernek bulunamadı.");
        return new(tenant.Slug, new()
        {
            Name = tenant.Name, LegalTitle = tenant.LegalTitle, President = tenant.President,
            DerbisCode = tenant.DerbisCode, TaxId = tenant.TaxId, City = tenant.City, District = tenant.District,
            Country = tenant.Country, Address = tenant.Address, PostalCode = tenant.PostalCode,
            ContactEmail = tenant.ContactEmail, ContactPhone = tenant.ContactPhone, Description = tenant.Description
        }, new()
        {
            WebsiteUrl = tenant.WebsiteUrl, FacebookUrl = tenant.FacebookUrl, InstagramUrl = tenant.InstagramUrl,
            XUrl = tenant.XUrl, LinkedInUrl = tenant.LinkedInUrl, YouTubeUrl = tenant.YouTubeUrl,
            TikTokUrl = tenant.TikTokUrl, ResearchCaveUrl = tenant.ResearchCaveUrl, WhatsAppNumber = tenant.WhatsAppNumber
        });
    }

    public Task SaveDetailsAsync(OrganizationDetailsDto details, CancellationToken ct = default) =>
        SaveDetailsAsync(details, (Email(details.ContactEmail), Text(details.ContactPhone, "Telefon", 40)), ct);

    public Task SaveInstitutionAsync(OrganizationDetailsDto details, CancellationToken ct = default) =>
        SaveDetailsAsync(details, null, ct);

    private async Task SaveDetailsAsync(OrganizationDetailsDto details, (string Email, string Phone)? contact, CancellationToken ct)
    {
        var id = await AuthorizeAsync(ct);
        // Validate every field before modifying the tracked entity.
        var name = Text(details.Name, "Dernek adı", 256, true);
        var legalTitle = Text(details.LegalTitle, "Resmi unvan", 256, true);
        var president = Text(details.President, "Dernek başkanı", 128);
        var derbisCode = Text(details.DerbisCode, "DERBİS kodu", 32);
        var taxId = Text(details.TaxId, "Vergi numarası", 16);
        var city = Text(details.City, "İl", 64);
        var district = Text(details.District, "İlçe", 64);
        var country = Text(details.Country, "Ülke", 64);
        var address = Text(details.Address, "Adres", 512);
        var postalCode = Text(details.PostalCode, "Posta kodu", 16);
        var description = ArticleContent.Normalize(details.Description, "Açıklama");
        var tenant = await FindAsync(id, ct);
        tenant.Name = name;
        tenant.LegalTitle = legalTitle;
        tenant.President = president;
        tenant.DerbisCode = derbisCode;
        tenant.TaxId = taxId;
        tenant.City = city;
        tenant.District = district;
        tenant.Country = country;
        tenant.Address = address;
        tenant.PostalCode = postalCode;
        if (contact is { } communication)
        {
            tenant.ContactEmail = communication.Email;
            tenant.ContactPhone = communication.Phone;
        }
        tenant.Description = description;
        AuditHelper.Append(db, tenantContext, user, "Dernek bilgileri güncellendi", "Ayarlar");
        await db.SaveChangesAsync(ct);
        tenantContext.Set(id, tenant.Slug, tenant.Name, tenantContext.IsPlatformAdmin);
    }

    public Task SaveSocialAsync(OrganizationSocialProfilesDto social, CancellationToken ct = default) =>
        SaveContactAsync(social, null, ct);

    public Task SaveContactAsync(string email, string phone, OrganizationSocialProfilesDto social, CancellationToken ct = default) =>
        SaveContactAsync(social, (Email(email), Text(phone, "Telefon", 40)), ct);

    private async Task SaveContactAsync(OrganizationSocialProfilesDto social, (string Email, string Phone)? contact, CancellationToken ct)
    {
        var id = await AuthorizeAsync(ct);
        var website = Url(social.WebsiteUrl, "Web sitesi");
        var facebook = Url(social.FacebookUrl, "Facebook");
        var instagram = Url(social.InstagramUrl, "Instagram");
        var x = Url(social.XUrl, "X");
        var linkedin = Url(social.LinkedInUrl, "LinkedIn");
        var youtube = Url(social.YouTubeUrl, "YouTube");
        var tiktok = Url(social.TikTokUrl, "TikTok");
        var researchCave = Url(social.ResearchCaveUrl, "ResearchCave");
        var whatsapp = Text(social.WhatsAppNumber, "WhatsApp numarası", 40);
        if (whatsapp.Length > 0 && !whatsapp.All(c => char.IsDigit(c) || c is '+' or ' ' or '-' or '(' or ')'))
            throw new InvalidOperationException("WhatsApp numarasını ülke koduyla giriniz.");
        var tenant = await FindAsync(id, ct);
        tenant.WebsiteUrl = website;
        tenant.FacebookUrl = facebook;
        tenant.InstagramUrl = instagram;
        tenant.XUrl = x;
        tenant.LinkedInUrl = linkedin;
        tenant.YouTubeUrl = youtube;
        tenant.TikTokUrl = tiktok;
        tenant.ResearchCaveUrl = researchCave;
        tenant.WhatsAppNumber = whatsapp;
        if (contact is { } details)
        {
            tenant.ContactEmail = details.Email;
            tenant.ContactPhone = details.Phone;
        }
        var action = contact.HasValue
            ? "İletişim, web sitesi ve sosyal medya bilgileri güncellendi"
            : "Web sitesi ve sosyal medya bilgileri güncellendi";
        AuditHelper.Append(db, tenantContext, user, action, "Ayarlar");
        await db.SaveChangesAsync(ct);
    }

    private async Task<Tenant> FindAsync(Guid id, CancellationToken ct) =>
        await db.Tenants.SingleOrDefaultAsync(t => t.Id == id, ct) ?? throw new InvalidOperationException("Dernek bulunamadı.");

    private static string Email(string raw)
    {
        var email = Text(raw, "E-posta", 256);
        if (email.Length > 0 && (!MailAddress.TryCreate(email, out var address) || address.Address != email))
            throw new InvalidOperationException("Geçerli bir e-posta adresi giriniz.");
        return email;
    }

    private static string Text(string? raw, string label, int max, bool required = false)
    {
        var value = raw?.Trim() ?? "";
        if (required && value.Length == 0) throw new InvalidOperationException($"{label} zorunludur.");
        if (value.Length > max) throw new InvalidOperationException($"{label} en fazla {max} karakter olabilir.");
        return value;
    }

    private static string Url(string? raw, string label)
    {
        var value = Text(raw, label, 512);
        if (value.Length == 0) return "";
        // Accept a domain or full URL; never accept a non-web scheme.
        if (!value.Contains("://", StringComparison.Ordinal)) value = "https://" + value;
        if (value.Length > 512 || !Uri.TryCreate(value, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp) ||
            string.IsNullOrWhiteSpace(uri.Host) || !string.IsNullOrEmpty(uri.UserInfo))
            throw new InvalidOperationException($"{label} için geçerli bir web adresi giriniz.");
        return value;
    }
}
