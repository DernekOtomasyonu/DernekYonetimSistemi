using Dernek.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dernek.Data.Configurations;

public class TenantConfiguration : IEntityTypeConfiguration<Tenant>
{
    public void Configure(EntityTypeBuilder<Tenant> b)
    {
        b.HasIndex(t => t.Slug).IsUnique();
        b.Property(t => t.Slug).HasMaxLength(64);
        b.Property(t => t.Name).HasMaxLength(256);
        b.Property(t => t.DerbisCode).HasMaxLength(32);
        b.Property(t => t.TaxId).HasMaxLength(16);
        b.Property(t => t.City).HasMaxLength(64);
        b.Property(t => t.District).HasMaxLength(64);
        b.Property(t => t.Country).HasMaxLength(64);
        b.Property(t => t.Address).HasMaxLength(512);
        b.Property(t => t.PostalCode).HasMaxLength(16);
        b.Property(t => t.ContactEmail).HasMaxLength(256);
        b.Property(t => t.ContactPhone).HasMaxLength(40);
        b.Property(t => t.Description).HasMaxLength(32000);
        b.Property(t => t.WebsiteUrl).HasMaxLength(512);
        b.Property(t => t.FacebookUrl).HasMaxLength(512);
        b.Property(t => t.InstagramUrl).HasMaxLength(512);
        b.Property(t => t.XUrl).HasMaxLength(512);
        b.Property(t => t.LinkedInUrl).HasMaxLength(512);
        b.Property(t => t.YouTubeUrl).HasMaxLength(512);
        b.Property(t => t.TikTokUrl).HasMaxLength(512);
        b.Property(t => t.ResearchCaveUrl).HasMaxLength(512);
        b.Property(t => t.WhatsAppNumber).HasMaxLength(40);
    }
}

public class AppUserConfiguration : IEntityTypeConfiguration<AppUser>
{
    public void Configure(EntityTypeBuilder<AppUser> b)
    {
        // E-posta kiracı icinde benzersiz (PlatformAdmin'de TenantId null).
        b.HasIndex(u => new { u.TenantId, u.Email }).IsUnique();
        b.Property(u => u.Email).HasMaxLength(256);
        b.Property(u => u.PasswordHash).HasMaxLength(256);
    }
}

public class MemberConfiguration : IEntityTypeConfiguration<Member>
{
    public void Configure(EntityTypeBuilder<Member> b)
    {
        b.HasIndex(m => new { m.TenantId, m.Email });
        b.HasIndex(m => new { m.TenantId, m.Code }).IsUnique();
        b.Property(m => m.Email).HasMaxLength(256);
        b.Property(m => m.Address).HasMaxLength(512);
    }
}

public class CodeConfiguration : IEntityTypeConfiguration<CashflowEntry>
{
    public void Configure(EntityTypeBuilder<CashflowEntry> b) => ConfigureBase(b);
    private static void ConfigureBase<TEntity>(EntityTypeBuilder<TEntity> b) where TEntity : TenantEntity
        => b.HasIndex(e => new { e.TenantId, e.Code });
}

public class DonorConfiguration : IEntityTypeConfiguration<Donor>
{
    public void Configure(EntityTypeBuilder<Donor> b)
    {
        b.HasIndex(d => new { d.TenantId, d.MemberId }).IsUnique().HasFilter("\"MemberId\" IS NOT NULL");
        b.HasIndex(d => new { d.TenantId, d.IdentityNumber });
        b.HasIndex(d => new { d.TenantId, d.Country, d.IdentityNumber }).IsUnique().HasFilter("\"Country\" IS NOT NULL AND \"IdentityNumber\" IS NOT NULL");
        b.Property(d => d.Revision).IsConcurrencyToken();
        b.Property(d => d.CreationHash).HasMaxLength(64);
        b.Property(d => d.IdentityNumber).HasMaxLength(64);
        b.Property(d => d.ContactPhone).HasMaxLength(40);
        b.Property(d => d.ContactEmail).HasMaxLength(256);
        b.Property(d => d.Country).HasMaxLength(128);
        b.Property(d => d.City).HasMaxLength(128);
        b.Property(d => d.District).HasMaxLength(128);
        b.Property(d => d.Address).HasMaxLength(512);
        b.Property(d => d.TaxOffice).HasMaxLength(128);
        b.Property(d => d.ContactPerson).HasMaxLength(256);
        b.Property(d => d.PrivacyNoticeReference).HasMaxLength(256);
        b.Property(d => d.PrivacyNoticeMethod).HasMaxLength(32);
        b.Property(d => d.CommunicationConsentReference).HasMaxLength(256);
        b.Property(d => d.CommunicationConsentMethod).HasMaxLength(32);
        b.Property(d => d.RegisteredByName).HasMaxLength(256);
    }
}

public class DonationConfiguration : IEntityTypeConfiguration<Donation>
{
    public void Configure(EntityTypeBuilder<Donation> b)
    {
        b.HasIndex(d => new { d.TenantId, d.ReceiptNo });
        b.HasIndex(d => new { d.TenantId, d.DonorId });
        b.HasIndex(d => new { d.TenantId, d.ProjectId });
        b.HasIndex(d => new { d.TenantId, d.CampaignId });
        b.HasIndex(d => new { d.TenantId, d.MemberId });
        b.Property(d => d.DonorType).HasMaxLength(64);
        b.Property(d => d.RecordedByName).HasMaxLength(256);
        b.Property(d => d.DonorName).HasMaxLength(256);
        b.Property(d => d.Campaign).HasMaxLength(256);
        b.Property(d => d.ReceiptNo).HasMaxLength(32);
    }
}

public class CampaignConfiguration : IEntityTypeConfiguration<Campaign>
{
    public void Configure(EntityTypeBuilder<Campaign> b)
    {
        b.HasIndex(c => new { c.TenantId, c.Code }).IsUnique();
        b.Property(c => c.Title).HasMaxLength(256);
    }
}

public class QurbaniConfiguration : IEntityTypeConfiguration<QurbaniRecord>
{
    public void Configure(EntityTypeBuilder<QurbaniRecord> b)
    {
        b.HasIndex(q => new { q.TenantId, q.CertificateNo });
        b.Property(q => q.CertificateNo).HasMaxLength(32);
        b.Property(q => q.MediaTitle).HasMaxLength(256);
    }
}

public class OrganizationTeamConfiguration : IEntityTypeConfiguration<OrganizationTeam>
{
    public void Configure(EntityTypeBuilder<OrganizationTeam> b)
    {
        b.HasIndex(t => new { t.TenantId, t.Code }).IsUnique();
        b.HasAlternateKey(t => new { t.TenantId, t.Id });
        b.Property(t => t.Name).HasMaxLength(128);
        b.Property(t => t.Description).HasMaxLength(32000);
    }
}

public class HrStaffConfiguration : IEntityTypeConfiguration<HrStaff>
{
    public void Configure(EntityTypeBuilder<HrStaff> b)
    {
        b.HasOne(s => s.Team).WithMany()
            .HasForeignKey(s => new { s.TenantId, s.TeamId })
            .HasPrincipalKey(t => new { t.TenantId, t.Id })
            .OnDelete(DeleteBehavior.Restrict);
        b.Property(s => s.Email).HasMaxLength(256);
        b.Property(s => s.Phone).HasMaxLength(40);
        b.Property(s => s.Bio).HasMaxLength(32000);
        b.Property(s => s.PhotoContentType).HasMaxLength(64);
    }
}
