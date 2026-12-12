using System.Linq.Expressions;
using Dernek.Data.Tenancy;
using Dernek.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Dernek.Data.Persistence;

/// <summary>
/// Tek PostgreSQL veritabanı için ortak EF Core modeli.
/// Enumlar string donusumu, decimal(18,2), jsonb/array gibi provider-ozel tip YOK.
/// Multitenant: TenantEntity'lerde global query filter (TenantId == aktif kiracı veya PlatformAdmin).
/// Filtre, akan TenantContext'i her sorguda yeniden okur (impersonation/tenant degisiminde dogru calisir).
/// </summary>
public class DernekDbContext : DbContext
{
    private readonly ITenantContext _tenantContext;

    public DernekDbContext(DbContextOptions<DernekDbContext> options, ITenantContext tenantContext) : base(options)
    {
        _tenantContext = tenantContext;
    }

    public DbSet<TelegramSettings> TelegramSettings => Set<TelegramSettings>();
    public DbSet<TelegramVideo> TelegramVideos => Set<TelegramVideo>();
    public DbSet<TenantAccessProfile> TenantAccessProfiles => Set<TenantAccessProfile>();
    public DbSet<RegulatoryForm> RegulatoryForms => Set<RegulatoryForm>();
    public DbSet<RegulatoryFormField> RegulatoryFormFields => Set<RegulatoryFormField>();
    public DbSet<PrivacyRequest> PrivacyRequests => Set<PrivacyRequest>();
    public DbSet<RetentionRule> RetentionRules => Set<RetentionRule>();
    public DbSet<DisposalCase> DisposalCases => Set<DisposalCase>();
    public DbSet<PostingAccount> PostingAccounts => Set<PostingAccount>();
    public DbSet<AccountingPeriod> AccountingPeriods => Set<AccountingPeriod>();
    public DbSet<BankStatement> BankStatements => Set<BankStatement>();
    public DbSet<BankStatementLine> BankStatementLines => Set<BankStatementLine>();
    public DbSet<GovernanceMeeting> GovernanceMeetings => Set<GovernanceMeeting>();
    public DbSet<GovernanceDecision> GovernanceDecisions => Set<GovernanceDecision>();
    public DbSet<RegisterBook> RegisterBooks => Set<RegisterBook>();
    public DbSet<RegisterEntry> RegisterEntries => Set<RegisterEntry>();
    public DbSet<TransferReference> TransferReferences => Set<TransferReference>();
    public DbSet<AddressDirectoryBranch> AddressBranches => Set<AddressDirectoryBranch>();
    public DbSet<AddressSeedRevision> AddressSeedRevisions => Set<AddressSeedRevision>();
    public DbSet<BankDefinition> Banks => Set<BankDefinition>();
    public DbSet<FinanceAccount> FinanceAccounts => Set<FinanceAccount>();
    public DbSet<CollectionAuthority> CollectionAuthorities => Set<CollectionAuthority>();
    public DbSet<ExternalReceipt> ExternalReceipts => Set<ExternalReceipt>();
    public DbSet<ExternalReceiptLine> ExternalReceiptLines => Set<ExternalReceiptLine>();
    public DbSet<EvidenceDocument> EvidenceDocuments => Set<EvidenceDocument>();
    public DbSet<ComplianceRecord> ComplianceRecords => Set<ComplianceRecord>();
    public DbSet<PrivacyDocument> PrivacyDocuments => Set<PrivacyDocument>();
    public DbSet<PrivacyEvent> PrivacyEvents => Set<PrivacyEvent>();
    public DbSet<Tenant> Tenants => Set<Tenant>();
    public DbSet<AppUser> Users => Set<AppUser>();
    public DbSet<MemberProfileImage> MemberProfileImages => Set<MemberProfileImage>();
    public DbSet<Member> Members => Set<Member>();
    public DbSet<Donor> Donors => Set<Donor>();
    public DbSet<DonorAccessRequest> DonorAccessRequests => Set<DonorAccessRequest>();
    public DbSet<DonorCrmLink> DonorCrmLinks => Set<DonorCrmLink>();
    public DbSet<Branch> Branches => Set<Branch>();
    public DbSet<CashflowEntry> CashflowEntries => Set<CashflowEntry>();
    public DbSet<Donation> Donations => Set<Donation>();
    public DbSet<ProjectEvent> ProjectEvents => Set<ProjectEvent>();
    public DbSet<OperationRegion> OperationRegions => Set<OperationRegion>();
    public DbSet<OperationSite> OperationSites => Set<OperationSite>();
    public DbSet<OperationEvent> OperationEvents => Set<OperationEvent>();
    public DbSet<CampaignSeason> CampaignSeasons => Set<CampaignSeason>();
    public DbSet<CampaignProduct> CampaignProducts => Set<CampaignProduct>();
    public DbSet<CampaignAnimal> CampaignAnimals => Set<CampaignAnimal>();
    public DbSet<CampaignEvidenceReview> CampaignEvidenceReviews => Set<CampaignEvidenceReview>();
    public DbSet<CampaignSpeciesRule> CampaignSpeciesRules => Set<CampaignSpeciesRule>();
    public DbSet<CampaignPrice> CampaignPrices => Set<CampaignPrice>();
    public DbSet<CampaignOperation> CampaignOperations => Set<CampaignOperation>();
    public DbSet<CampaignOrder> CampaignOrders => Set<CampaignOrder>();
    public DbSet<CampaignOrderLine> CampaignOrderLines => Set<CampaignOrderLine>();
    public DbSet<CampaignOrderPayment> CampaignOrderPayments => Set<CampaignOrderPayment>();
    public DbSet<CampaignOrderRefund> CampaignOrderRefunds => Set<CampaignOrderRefund>();
    public DbSet<CampaignShare> CampaignShares => Set<CampaignShare>();
    public DbSet<ProxyAuthorization> ProxyAuthorizations => Set<ProxyAuthorization>();
    public DbSet<ProxyShare> ProxyShares => Set<ProxyShare>();
    public DbSet<CapacityReservation> CapacityReservations => Set<CapacityReservation>();
    public DbSet<CampaignShareEvent> CampaignShareEvents => Set<CampaignShareEvent>();
    public DbSet<Campaign> Campaigns => Set<Campaign>();
    public DbSet<QurbaniRecord> QurbaniRecords => Set<QurbaniRecord>();
    public DbSet<SocialAidTracking> SocialAidTrackings => Set<SocialAidTracking>();
    public DbSet<CashAid> CashAids => Set<CashAid>();
    public DbSet<InKindInventory> InKindInventory => Set<InKindInventory>();
    public DbSet<InventoryMovement> InventoryMovements => Set<InventoryMovement>();
    public DbSet<SustainableProgram> SustainablePrograms => Set<SustainableProgram>();
    public DbSet<ContentArticle> Articles => Set<ContentArticle>();
    public DbSet<DigitalChannelMetric> DigitalChannels => Set<DigitalChannelMetric>();
    public DbSet<LedgerEntry> LedgerEntries => Set<LedgerEntry>();
    public DbSet<CrmContact> CrmContacts => Set<CrmContact>();
    public DbSet<HrStaff> HrStaff => Set<HrStaff>();
    public DbSet<OrganizationTeam> OrganizationTeams => Set<OrganizationTeam>();
    public DbSet<IntegrationItem> Integrations => Set<IntegrationItem>();
    public DbSet<ProductivityTask> ProductivityTasks => Set<ProductivityTask>();
    public DbSet<AutomationRule> AutomationRules => Set<AutomationRule>();
    public DbSet<AuditLogEntry> AuditLogs => Set<AuditLogEntry>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(DernekDbContext).Assembly);

        modelBuilder.Entity<Donation>().HasOne<SustainableProgram>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.SustainableProgramId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<SocialAidTracking>().HasOne<HrStaff>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.CaseworkerStaffId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<InKindInventory>().HasAlternateKey(x => new { x.TenantId, x.Id });
        modelBuilder.Entity<InventoryMovement>(b =>
        {
            b.HasOne<InKindInventory>().WithMany().HasForeignKey(x => new { x.TenantId, x.InventoryId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            b.HasIndex(x => new { x.TenantId, x.InventoryId, x.CreatedAtUtc });
            b.Property(x => x.Destination).HasMaxLength(200);
            b.ToTable(t => t.HasCheckConstraint("CK_InventoryMovement_Amounts", "\"Quantity\" >= 0 AND \"PreviousStock\" >= 0 AND \"RemainingStock\" >= 0 AND ((\"Kind\" = 'Dispatch' AND \"Quantity\" > 0 AND \"PreviousStock\" - \"Quantity\" = \"RemainingStock\") OR (\"Kind\" IN ('OpeningBalance', 'Receipt') AND \"PreviousStock\" + \"Quantity\" = \"RemainingStock\"))"));
        });
        modelBuilder.Entity<MemberSocialLink>(b =>
        {
            b.HasOne<Member>().WithMany().HasForeignKey(x => new { x.TenantId, x.MemberId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Cascade);
            b.HasIndex(x => new { x.TenantId, x.MemberId, x.Url }).IsUnique();
            b.Property(x => x.Platform).HasMaxLength(60);
            b.Property(x => x.Url).HasMaxLength(500);
            b.Property(x => x.Revision).IsConcurrencyToken();
        });
        modelBuilder.Entity<Member>().HasAlternateKey(x => new { x.TenantId, x.Id });
        modelBuilder.Entity<MemberProfileImage>(b =>
        {
            b.HasIndex(x => new { x.TenantId, x.MemberId, x.Kind }).IsUnique();
            b.HasOne<Member>().WithMany().HasForeignKey(x => new { x.TenantId, x.MemberId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Cascade);
            b.Property(x => x.ContentType).HasMaxLength(40);
        });
        modelBuilder.Entity<OperationRegion>(b =>
        {
            b.HasAlternateKey(x => new { x.TenantId, x.Id });
            b.HasAlternateKey(x => new { x.TenantId, x.CountryCode, x.Id });
            b.Property(x => x.CountryCode).HasMaxLength(2);
            b.Property(x => x.Name).HasMaxLength(150);
            b.Property(x => x.NormalizedPath).HasMaxLength(200);
            b.Property(x => x.TimeZoneId).HasMaxLength(100);
            b.HasIndex(x => new { x.TenantId, x.CountryCode, x.NormalizedPath }).IsUnique();
            b.HasOne(x => x.Parent).WithMany().HasForeignKey(x => new { x.TenantId, x.CountryCode, x.ParentId })
                .HasPrincipalKey(x => new { x.TenantId, x.CountryCode, x.Id }).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<Donor>().HasAlternateKey(x=>new{x.TenantId,x.Id});
        modelBuilder.Entity<Donor>().HasOne<Member>().WithMany()
            .HasForeignKey(x=>new{x.TenantId,x.MemberId}).HasPrincipalKey(x=>new{x.TenantId,x.Id}).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<CrmContact>().HasAlternateKey(x=>new{x.TenantId,x.Id});
        modelBuilder.Entity<EvidenceDocument>().HasAlternateKey(x=>new{x.TenantId,x.Id});
        modelBuilder.Entity<DonorAccessRequest>(b =>
        {
            b.Property(x=>x.Revision).IsConcurrencyToken();
            b.HasIndex(x=>new{x.TenantId,x.DonorId,x.Channel}).IsUnique().HasFilter("\"Status\" = 'Prepared'");
            b.HasOne(x=>x.Donor).WithMany().HasForeignKey(x=>new{x.TenantId,x.DonorId}).HasPrincipalKey(x=>new{x.TenantId,x.Id}).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x=>x.Evidence).WithMany().HasForeignKey(x=>new{x.TenantId,x.EvidenceId}).HasPrincipalKey(x=>new{x.TenantId,x.Id}).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<DonorCrmLink>(b =>
        {
            b.Property(x=>x.Revision).IsConcurrencyToken();
            b.HasIndex(x=>new{x.TenantId,x.CrmContactId}).IsUnique().HasFilter("\"RevokedAtUtc\" IS NULL");
            b.HasOne(x=>x.Donor).WithMany().HasForeignKey(x=>new{x.TenantId,x.DonorId}).HasPrincipalKey(x=>new{x.TenantId,x.Id}).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x=>x.CrmContact).WithMany().HasForeignKey(x=>new{x.TenantId,x.CrmContactId}).HasPrincipalKey(x=>new{x.TenantId,x.Id}).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x=>x.Evidence).WithMany().HasForeignKey(x=>new{x.TenantId,x.EvidenceId}).HasPrincipalKey(x=>new{x.TenantId,x.Id}).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<Branch>().HasAlternateKey(x => new { x.TenantId, x.Id });
        modelBuilder.Entity<OperationSite>(b =>
        {
            b.HasAlternateKey(x => new { x.TenantId, x.Id });
            b.Property(x => x.Name).HasMaxLength(150);
            b.Property(x => x.NormalizedName).HasMaxLength(150);
            b.Property(x => x.TimeZoneId).HasMaxLength(100);
            b.Property(x => x.Revision).IsConcurrencyToken();
            b.HasIndex(x => new { x.TenantId, x.RegionId, x.NormalizedName }).IsUnique();
            b.HasOne(x => x.Region).WithMany().HasForeignKey(x => new { x.TenantId, x.RegionId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.Branch).WithMany().HasForeignKey(x => new { x.TenantId, x.BranchId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<OperationEvent>(b =>
        {
            b.HasIndex(x => new { x.TenantId, x.AggregateId, x.Revision, x.Kind }).IsUnique();
            b.HasIndex(x => new { x.ProcessedAtUtc, x.CreatedAtUtc });
        });
        modelBuilder.Entity<CampaignOperation>().HasOne(x => x.Region).WithMany()
            .HasForeignKey(x => new { x.TenantId, x.RegionId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<CampaignSeason>(b =>
        {
            b.HasAlternateKey(x=>new{x.TenantId,x.Id});
            b.Property(x=>x.Name).HasMaxLength(200);
            b.Property(x=>x.Revision).IsConcurrencyToken();
        });
        modelBuilder.Entity<CampaignOperation>().HasAlternateKey(x=>new{x.TenantId,x.Id});
        modelBuilder.Entity<CampaignOperation>().HasOne(x=>x.Season).WithMany()
            .HasForeignKey(x=>new{x.TenantId,x.SeasonId}).HasPrincipalKey(x=>new{x.TenantId,x.Id}).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<CampaignProduct>(b =>
        {
            b.HasAlternateKey(x=>new{x.TenantId,x.Id});
            b.HasOne(x=>x.Operation).WithMany().HasForeignKey(x=>new{x.TenantId,x.OperationId}).HasPrincipalKey(x=>new{x.TenantId,x.Id}).OnDelete(DeleteBehavior.Restrict);
            b.Property(x=>x.Title).HasMaxLength(200);
            b.Property(x=>x.Revision).IsConcurrencyToken();
        });
        modelBuilder.Entity<CampaignPrice>(b =>
        {
            b.HasOne(x=>x.Product).WithMany().HasForeignKey(x=>new{x.TenantId,x.ProductId}).HasPrincipalKey(x=>new{x.TenantId,x.Id}).OnDelete(DeleteBehavior.Restrict);
            b.HasIndex(x=>new{x.TenantId,x.ProductId,x.Currency,x.StartUtc});
            b.Property(x=>x.Revision).IsConcurrencyToken();
        });
        modelBuilder.Entity<Campaign>().HasAlternateKey(x => new { x.TenantId, x.Id });
        modelBuilder.Entity<CampaignOperation>(b =>
        {
            b.HasIndex(x => new { x.TenantId, x.CampaignId }).IsUnique();
            b.HasOne(x => x.Campaign).WithMany().HasForeignKey(x => new { x.TenantId, x.CampaignId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            b.Property(x => x.Revision).IsConcurrencyToken();
            b.Property(x => x.CloseReason).HasMaxLength(500);
            b.Property(x => x.CreationHash).HasMaxLength(64);
        });
        modelBuilder.Entity<CampaignOrder>(b =>
        {
            b.HasAlternateKey(x=>new{x.TenantId,x.Id});
            b.HasAlternateKey(x=>new{x.TenantId,x.OperationId,x.Id});
            b.Property(x=>x.Revision).IsConcurrencyToken();
            b.Property(x=>x.CreationHash).HasMaxLength(64);
            b.Property(x=>x.CancellationReason).HasMaxLength(500);
            b.HasOne(x=>x.Operation).WithMany().HasForeignKey(x=>new{x.TenantId,x.OperationId}).HasPrincipalKey(x=>new{x.TenantId,x.Id}).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x=>x.Donor).WithMany().HasForeignKey(x=>new{x.TenantId,x.DonorId}).HasPrincipalKey(x=>new{x.TenantId,x.Id}).OnDelete(DeleteBehavior.Restrict);
            b.ToTable(t=>t.HasCheckConstraint("CK_CampaignOrders_Total","CAST(\"TotalAmount\" AS numeric) > 0"));
        });
        modelBuilder.Entity<CampaignProduct>().HasAlternateKey(x=>new{x.TenantId,x.OperationId,x.Id});
        modelBuilder.Entity<CampaignPrice>().HasAlternateKey(x=>new{x.TenantId,x.ProductId,x.Id});
        modelBuilder.Entity<CampaignOrderLine>(b =>
        {
            b.HasOne(x=>x.Order).WithMany().HasForeignKey(x=>new{x.TenantId,x.OperationId,x.OrderId}).HasPrincipalKey(x=>new{x.TenantId,x.OperationId,x.Id}).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x=>x.Product).WithMany().HasForeignKey(x=>new{x.TenantId,x.OperationId,x.ProductId}).HasPrincipalKey(x=>new{x.TenantId,x.OperationId,x.Id}).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x=>x.Price).WithMany().HasForeignKey(x=>new{x.TenantId,x.ProductId,x.PriceId}).HasPrincipalKey(x=>new{x.TenantId,x.ProductId,x.Id}).OnDelete(DeleteBehavior.Restrict);
            b.Property(x=>x.ProductTitle).HasMaxLength(200);
            b.ToTable(t=>t.HasCheckConstraint("CK_CampaignOrderLines_Amount","\"Quantity\" > 0 AND CAST(\"UnitAmount\" AS numeric) > 0 AND CAST(\"LineTotal\" AS numeric) = ROUND(\"Quantity\" * CAST(\"UnitAmount\" AS numeric),2)"));
        });
        modelBuilder.Entity<Donation>().HasAlternateKey(x=>new{x.TenantId,x.Id});
        modelBuilder.Entity<CashflowEntry>().HasAlternateKey(x=>new{x.TenantId,x.Id});
        modelBuilder.Entity<CampaignOrderPayment>(b =>
        {
            b.HasAlternateKey(x=>new{x.TenantId,x.Id});
            b.HasIndex(x=>new{x.TenantId,x.DonationId}).IsUnique();
            b.HasOne(x=>x.Order).WithMany().HasForeignKey(x=>new{x.TenantId,x.OrderId}).HasPrincipalKey(x=>new{x.TenantId,x.Id}).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x=>x.Donation).WithMany().HasForeignKey(x=>new{x.TenantId,x.DonationId}).HasPrincipalKey(x=>new{x.TenantId,x.Id}).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<CampaignOrderRefund>(b =>
        {
            b.HasIndex(x=>new{x.TenantId,x.CashflowEntryId}).IsUnique();
            b.Property(x=>x.Reason).HasMaxLength(500);
            b.Property(x=>x.CancellationReason).HasMaxLength(500);
            b.Property(x=>x.Revision).IsConcurrencyToken();
            b.HasOne(x=>x.Payment).WithMany().HasForeignKey(x=>new{x.TenantId,x.PaymentId}).HasPrincipalKey(x=>new{x.TenantId,x.Id}).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x=>x.CashflowEntry).WithMany().HasForeignKey(x=>new{x.TenantId,x.CashflowEntryId}).HasPrincipalKey(x=>new{x.TenantId,x.Id}).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<CampaignOrderLine>().HasAlternateKey(x=>new{x.TenantId,x.OrderId,x.Id});
        modelBuilder.Entity<ProxyAuthorization>(b =>
        {
            b.HasAlternateKey(x=>new{x.TenantId,x.OrderId,x.Id});
            b.Property(x=>x.Revision).IsConcurrencyToken();
            b.Property(x=>x.CreationHash).HasMaxLength(64);
            b.Property(x=>x.GrantorReference).HasMaxLength(200);
            b.Property(x=>x.ScopeText).HasMaxLength(500);
            b.Property(x=>x.ReviewReason).HasMaxLength(500);
            b.Property(x=>x.RevocationReason).HasMaxLength(500);
            b.HasOne(x=>x.Order).WithMany().HasForeignKey(x=>new{x.TenantId,x.OrderId}).HasPrincipalKey(x=>new{x.TenantId,x.Id}).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x=>x.Evidence).WithMany().HasForeignKey(x=>new{x.TenantId,x.EvidenceId}).HasPrincipalKey(x=>new{x.TenantId,x.Id}).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<EvidenceDocument>().WithMany().HasForeignKey(x=>new{x.TenantId,x.ReviewEvidenceId}).HasPrincipalKey(x=>new{x.TenantId,x.Id}).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<EvidenceDocument>().WithMany().HasForeignKey(x=>new{x.TenantId,x.RevocationEvidenceId}).HasPrincipalKey(x=>new{x.TenantId,x.Id}).OnDelete(DeleteBehavior.Restrict);
            b.ToTable(t=>t.HasCheckConstraint("CK_ProxyAuthorization_Dates","\"ValidUntilUtc\" IS NULL OR \"ValidUntilUtc\" > \"GrantedAtUtc\""));
        });
        modelBuilder.Entity<CampaignShare>(b =>
        {
            b.HasAlternateKey(x=>new{x.TenantId,x.OrderId,x.Id});
            b.HasIndex(x=>new{x.TenantId,x.OrderLineId,x.UnitNumber}).IsUnique();
            b.Property(x=>x.Revision).IsConcurrencyToken();
            b.HasOne(x=>x.Order).WithMany().HasForeignKey(x=>new{x.TenantId,x.OrderId}).HasPrincipalKey(x=>new{x.TenantId,x.Id}).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x=>x.OrderLine).WithMany().HasForeignKey(x=>new{x.TenantId,x.OrderId,x.OrderLineId}).HasPrincipalKey(x=>new{x.TenantId,x.OrderId,x.Id}).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x=>x.ActiveProxy).WithMany().HasForeignKey(x=>new{x.TenantId,x.OrderId,x.ActiveProxyId}).HasPrincipalKey(x=>new{x.TenantId,x.OrderId,x.Id}).OnDelete(DeleteBehavior.Restrict);
            b.ToTable(t=>t.HasCheckConstraint("CK_CampaignShare_Number","\"UnitNumber\" > 0"));
        });
        modelBuilder.Entity<ProxyShare>(b =>
        {
            b.HasIndex(x=>new{x.TenantId,x.ProxyId,x.ShareId}).IsUnique();
            b.HasOne(x=>x.Proxy).WithMany().HasForeignKey(x=>new{x.TenantId,x.OrderId,x.ProxyId}).HasPrincipalKey(x=>new{x.TenantId,x.OrderId,x.Id}).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x=>x.Share).WithMany().HasForeignKey(x=>new{x.TenantId,x.OrderId,x.ShareId}).HasPrincipalKey(x=>new{x.TenantId,x.OrderId,x.Id}).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<CampaignProduct>().ToTable(t=>t.HasCheckConstraint("CK_CampaignProduct_Capacity","\"CapacityUnits\" IS NULL OR \"CapacityUnits\" > 0"));
        modelBuilder.Entity<CampaignOrderLine>().HasAlternateKey(x=>new{x.TenantId,x.OrderId,x.OperationId,x.ProductId,x.Id});
        modelBuilder.Entity<CapacityReservation>(b =>
        {
            b.HasIndex(x=>new{x.TenantId,x.OrderLineId}).IsUnique().HasFilter("\"Status\" IN ('Active','Converted')");
            b.HasIndex(x=>new{x.TenantId,x.OrderLineId,x.CommandId}).IsUnique();
            b.HasIndex(x=>new{x.TenantId,x.OperationId,x.Status,x.ExpiresAtUtc});
            b.Property(x=>x.Revision).IsConcurrencyToken();
            b.Property(x=>x.ReleaseReason).HasMaxLength(500);
            b.HasOne(x=>x.OrderLine).WithMany().HasForeignKey(x=>new{x.TenantId,x.OrderId,x.OperationId,x.ProductId,x.OrderLineId}).HasPrincipalKey(x=>new{x.TenantId,x.OrderId,x.OperationId,x.ProductId,x.Id}).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x=>x.Product).WithMany().HasForeignKey(x=>new{x.TenantId,x.OperationId,x.ProductId}).HasPrincipalKey(x=>new{x.TenantId,x.OperationId,x.Id}).OnDelete(DeleteBehavior.Restrict);
            b.ToTable(t=>t.HasCheckConstraint("CK_CapacityReservation_Units","\"Units\" > 0 AND \"RequestedTtlMinutes\" BETWEEN 5 AND 1440"));
        });
        modelBuilder.Entity<CampaignShareEvent>(b =>
        {
            b.HasIndex(x=>new{x.TenantId,x.ShareId,x.ChangeId}).IsUnique();
            b.Property(x=>x.Reason).HasMaxLength(500);
            b.HasOne(x=>x.Share).WithMany().HasForeignKey(x=>new{x.TenantId,x.OrderId,x.ShareId}).HasPrincipalKey(x=>new{x.TenantId,x.OrderId,x.Id}).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<CampaignAnimalSlot>().HasOne<CampaignAnimal>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.AnimalId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<TenantAccessProfile>().HasOne<EvidenceDocument>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.AnimalReviewMandateId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<CampaignAnimal>().HasOne<EvidenceDocument>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.ReviewEvidenceId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<CampaignAnimal>().HasOne<EvidenceDocument>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.ReviewerMandateId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<CampaignAnimalGroup>().HasOne<CampaignOperation>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.OperationId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<CampaignAnimalGroup>().HasOne<OperationSite>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.SiteId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<CampaignGroupMember>().HasOne<CampaignAnimalGroup>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.OperationId, x.SiteId, x.GroupId }).HasPrincipalKey(x => new { x.TenantId, x.OperationId, x.SiteId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<CampaignGroupMember>().HasOne<CampaignAnimal>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.OperationId, x.SiteId, x.AnimalId }).HasPrincipalKey(x => new { x.TenantId, x.OperationId, x.SiteId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<TenantAccessProfile>().HasOne<OperationRegion>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.RegistryRegionId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<CampaignRegistryChange>().HasOne<EvidenceDocument>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.EvidenceId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<CampaignRegistryChange>().HasIndex(x => new { x.TenantId, x.AggregateId, x.CreatedAtUtc });
        modelBuilder.Entity<CampaignAnimalSlot>().ToTable(t => t.HasCheckConstraint("CK_AnimalSlot_Number", "\"Number\" BETWEEN 1 AND 10000"));
        modelBuilder.Entity<CampaignAnimal>().ToTable(t => t.HasCheckConstraint("CK_Animal_Review",
            """("ApprovedBy" IS NULL AND "ApprovedAtUtc" IS NULL AND "ReviewEvidenceId" IS NULL AND "ReviewerMandateId" IS NULL AND "CapacitySnapshot" IS NULL) OR ("ApprovedBy" IS NOT NULL AND "ApprovedBy" <> "CreatedBy" AND "ApprovedAtUtc" IS NOT NULL AND "ReviewEvidenceId" IS NOT NULL AND "ReviewerMandateId" IS NOT NULL AND "CapacitySnapshot" IS NOT NULL AND "CapacitySnapshot" BETWEEN 1 AND 10000)"""));
        modelBuilder.Entity<CampaignAnimalGroup>().ToTable(t => t.HasCheckConstraint("CK_AnimalGroup_Review",
            """("ApprovedBy" IS NULL AND "ApprovedAtUtc" IS NULL) OR ("ApprovedBy" IS NOT NULL AND "ApprovedBy" <> "CreatedBy" AND "ApprovedAtUtc" IS NOT NULL AND NOT "Cancelled")"""));
        modelBuilder.Entity<OperationReportExport>().HasIndex(x => new { x.TenantId, x.OwnerId, x.ExpiresUtc });
        modelBuilder.Entity<ProjectAttendance>(b =>
        {
            b.HasIndex(x => new { x.TenantId, x.ProjectId, x.MemberId }).IsUnique();
            b.HasOne<ProjectEvent>().WithMany().HasForeignKey(x => new { x.TenantId, x.ProjectId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<Member>().WithMany().HasForeignKey(x => new { x.TenantId, x.MemberId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<WaterProject>().HasOne<ProjectEvent>().WithMany().HasForeignKey(x => new { x.TenantId, x.ProjectEventId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<WaterProject>().HasOne<CampaignOperation>().WithMany().HasForeignKey(x => new { x.TenantId, x.OperationId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<WaterProject>().HasOne<OperationSite>().WithMany().HasForeignKey(x => new { x.TenantId, x.SiteId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<WaterProjectProduct>().HasOne<WaterProject>().WithMany().HasForeignKey(x => new { x.TenantId, x.OperationId, x.WaterProjectId })
            .HasPrincipalKey(x => new { x.TenantId, x.OperationId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<WaterProjectProduct>().HasOne<CampaignProduct>().WithMany().HasForeignKey(x => new { x.TenantId, x.OperationId, x.ProductId })
            .HasPrincipalKey(x => new { x.TenantId, x.OperationId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<CampaignOrder>().HasOne<WaterProject>().WithMany().HasForeignKey(x => new { x.TenantId, x.OperationId, x.WaterProjectId })
            .HasPrincipalKey(x => new { x.TenantId, x.OperationId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<WaterStage>().HasOne<WaterProject>().WithMany().HasForeignKey(x => new { x.TenantId, x.OperationId, x.SiteId, x.WaterProjectId })
            .HasPrincipalKey(x => new { x.TenantId, x.OperationId, x.SiteId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<WaterStage>().HasOne<WaterStage>().WithMany().HasForeignKey(x => new { x.TenantId, x.WaterProjectId, x.PrerequisiteId })
            .HasPrincipalKey(x => new { x.TenantId, x.WaterProjectId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<OperationFieldTask>().HasOne<WaterStage>().WithMany().HasForeignKey(x => new { x.TenantId, x.OperationId, x.SiteId, x.WaterStageId })
            .HasPrincipalKey(x => new { x.TenantId, x.OperationId, x.SiteId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<WaterProjectDecision>().HasOne<WaterProject>().WithMany().HasForeignKey(x => new { x.TenantId, x.WaterProjectId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<WaterProjectDecision>().HasOne<EvidenceDocument>().WithMany().HasForeignKey(x => new { x.TenantId, x.EvidenceId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<FieldMediaDecision>(b =>
        {
            b.HasOne<FieldMedia>().WithMany().HasForeignKey(x => new { x.TenantId, x.MediaId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<EvidenceDocument>().WithMany().HasForeignKey(x => new { x.TenantId, x.EvidenceId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            b.HasIndex(x => new { x.TenantId, x.MediaId, x.InputRevision }).IsUnique();
        });
        modelBuilder.Entity<FieldMediaWaterOrder>().HasOne<FieldMedia>().WithMany().HasForeignKey(x => new { x.TenantId, x.MediaId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<FieldMediaWaterOrder>().HasOne<CampaignOrder>().WithMany().HasForeignKey(x => new { x.TenantId, x.OrderId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<WaterProject>().Property(x => x.Revision).IsConcurrencyToken();
        modelBuilder.Entity<WaterProject>().HasIndex(x => new { x.TenantId, x.ProjectEventId }).IsUnique();
        modelBuilder.Entity<WaterProject>().ToTable(t => t.HasCheckConstraint("CK_WaterProject_Target", """ "Target" > 0 AND ("FixedCapacity" IS NULL OR "FixedCapacity" > 0) """));
        modelBuilder.Entity<WaterProjectProduct>().HasIndex(x => new { x.TenantId, x.ProductId }).IsUnique();
        modelBuilder.Entity<WaterProjectDecision>().HasIndex(x => new { x.TenantId, x.WaterProjectId, x.Status }).IsUnique();
        modelBuilder.Entity<FieldMediaWaterOrder>().HasIndex(x => new { x.TenantId, x.MediaId, x.OrderId }).IsUnique();
        modelBuilder.Entity<OperationFieldTask>().HasIndex(x => new { x.TenantId, x.WaterStageId }).IsUnique().HasFilter(""" "WaterStageId" IS NOT NULL AND "State" <> 'Cancelled' """);
        modelBuilder.Entity<OperationFieldTask>().ToTable(t => t.HasCheckConstraint("CK_FieldTask_Target",
            """("PlanId" IS NOT NULL AND "AnimalId" IS NOT NULL AND "WaterStageId" IS NULL) OR ("PlanId" IS NULL AND "AnimalId" IS NULL AND "WaterStageId" IS NOT NULL)"""));
        modelBuilder.Entity<FieldMedia>().HasOne<OperationFieldTask>().WithMany().HasForeignKey(x => new { x.TenantId, x.TaskId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<FieldMedia>().HasOne<FieldStaffGrant>().WithMany().HasForeignKey(x => new { x.TenantId, x.GrantId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<FieldMedia>().HasOne<EvidenceDocument>().WithMany().HasForeignKey(x => new { x.TenantId, x.PrivacyEvidenceId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<FieldMedia>().HasOne<EvidenceDocument>().WithMany().HasForeignKey(x => new { x.TenantId, x.ReviewEvidenceId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<FieldMediaShare>().HasOne<CampaignShare>().WithMany().HasForeignKey(x => new { x.TenantId, x.ShareId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<FieldMediaPart>().HasOne<FieldMedia>().WithMany().HasForeignKey(x => new { x.TenantId, x.MediaId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<FieldMediaFile>().HasOne<FieldMedia>().WithMany().HasForeignKey(x => new { x.TenantId, x.MediaId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<FieldMediaShare>().HasOne<FieldMedia>().WithMany().HasForeignKey(x => new { x.TenantId, x.MediaId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<DonorAccessRequest>().HasIndex(x => x.InvitationHash).IsUnique();
        modelBuilder.Entity<DonorAccessRequest>().HasIndex(x => x.SessionHash).IsUnique();
        modelBuilder.Entity<FieldMedia>().Property(x => x.Revision).IsConcurrencyToken();
        modelBuilder.Entity<FieldMediaPart>().HasIndex(x => new { x.TenantId, x.MediaId, x.Number }).IsUnique();
        modelBuilder.Entity<FieldMediaFile>().HasIndex(x => new { x.TenantId, x.MediaId }).IsUnique();
        modelBuilder.Entity<FieldMediaShare>().HasIndex(x => new { x.TenantId, x.MediaId, x.ShareId }).IsUnique();
        modelBuilder.Entity<FieldMedia>().HasIndex(x => new { x.TenantId, x.TaskId, x.GrantId, x.ExpectedHash }).IsUnique();
        modelBuilder.Entity<OperationFieldTask>(b =>
        {
            b.Property(x => x.Revision).IsConcurrencyToken();
            b.Property(x => x.Title).HasMaxLength(160);
            b.HasOne<EvidenceDocument>().WithMany().HasForeignKey(x => new { x.TenantId, x.LocationBasisId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            b.HasIndex(x => new { x.TenantId, x.PlanId, x.AnimalId }).IsUnique().HasFilter(""" "State" <> 'Cancelled' """);
            b.HasOne<CampaignAllocationPlan>().WithMany().HasForeignKey(x => new { x.TenantId, x.OperationId, x.PlanId })
                .HasPrincipalKey(x => new { x.TenantId, x.OperationId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<CampaignAnimal>().WithMany().HasForeignKey(x => new { x.TenantId, x.OperationId, x.SiteId, x.AnimalId })
                .HasPrincipalKey(x => new { x.TenantId, x.OperationId, x.SiteId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<FieldStaffGrant>().WithMany().HasForeignKey(x => new { x.TenantId, x.OperationId, x.SiteId, x.GrantId })
                .HasPrincipalKey(x => new { x.TenantId, x.OperationId, x.SiteId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<OperationTaskEvent>(b =>
        {
            b.HasOne<OperationFieldTask>().WithMany().HasForeignKey(x => new { x.TenantId, x.TaskId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<EvidenceDocument>().WithMany().HasForeignKey(x => new { x.TenantId, x.EvidenceId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            b.HasIndex(x => new { x.TenantId, x.TaskId, x.CreatedAtUtc });
        });
        modelBuilder.Entity<OperationFieldTeam>().HasOne<OrganizationTeam>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.OrganizationTeamId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<OperationFieldTeam>().HasOne<CampaignOperation>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.OperationId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<OperationFieldTeam>().HasOne<OperationSite>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.SiteId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<FieldStaffGrant>().HasOne<HrStaff>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.StaffId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<FieldStaffGrant>().HasOne<EvidenceDocument>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.EvidenceId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<OperationFieldTeam>().HasIndex(x => new { x.TenantId, x.OperationId, x.SiteId, x.OrganizationTeamId }).IsUnique();
        modelBuilder.Entity<OperationFieldTeam>().ToTable(t => t.HasCheckConstraint("CK_FieldTeam_Capacity", "\"Capacity\" > 0"));
        modelBuilder.Entity<FieldStaffGrant>(b =>
        {
            b.HasOne<OperationFieldTeam>().WithMany().HasForeignKey(x => new { x.TenantId, x.OperationId, x.SiteId, x.FieldTeamId })
                .HasPrincipalKey(x => new { x.TenantId, x.OperationId, x.SiteId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            b.Property(x => x.Revision).IsConcurrencyToken();
            b.HasIndex(x => new { x.TenantId, x.InviteHash }).IsUnique();
            b.HasIndex(x => new { x.TenantId, x.FieldTeamId, x.StaffId }).IsUnique().HasFilter(""" "RevokedAtUtc" IS NULL """);
            b.HasIndex(x => new { x.TenantId, x.FieldTeamId, x.ExpectedTelegramId }).IsUnique().HasFilter(""" "RevokedAtUtc" IS NULL """);
            b.HasIndex(x => new { x.TenantId, x.FieldTeamId }).IsUnique().HasFilter(""" "RevokedAtUtc" IS NULL AND "Lead" """);
        });
        modelBuilder.Entity<OperationTrackingLabel>(b =>
        {
            b.Property(x => x.Revision).IsConcurrencyToken();
            b.HasIndex(x => new { x.TenantId, x.TokenHash }).IsUnique();
            b.HasIndex(x => new { x.TenantId, x.AnimalId }).IsUnique().HasFilter(""" "RevokedAtUtc" IS NULL AND "AnimalId" IS NOT NULL """);
            b.HasIndex(x => new { x.TenantId, x.GroupId }).IsUnique().HasFilter(""" "RevokedAtUtc" IS NULL AND "GroupId" IS NOT NULL """);
            b.HasOne<CampaignAnimal>().WithMany().HasForeignKey(x => new { x.TenantId, x.OperationId, x.AnimalId })
                .HasPrincipalKey(x => new { x.TenantId, x.OperationId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<CampaignAnimalGroup>().WithMany().HasForeignKey(x => new { x.TenantId, x.OperationId, x.GroupId })
                .HasPrincipalKey(x => new { x.TenantId, x.OperationId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            b.HasIndex(x => new { x.TenantId, x.WaterProjectId }).IsUnique().HasFilter(""" "RevokedAtUtc" IS NULL AND "WaterProjectId" IS NOT NULL """);
            b.HasIndex(x => new { x.TenantId, x.ShareId }).IsUnique().HasFilter(""" "RevokedAtUtc" IS NULL AND "ShareId" IS NOT NULL """);
            b.HasOne<WaterProject>().WithMany().HasForeignKey(x => new { x.TenantId, x.OperationId, x.WaterProjectId })
                .HasPrincipalKey(x => new { x.TenantId, x.OperationId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<CampaignShare>().WithMany().HasForeignKey(x => new { x.TenantId, x.ShareId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            b.ToTable(t => t.HasCheckConstraint("CK_TrackingLabel_Target", """CASE WHEN "AnimalId" IS NULL THEN 0 ELSE 1 END + CASE WHEN "GroupId" IS NULL THEN 0 ELSE 1 END + CASE WHEN "WaterProjectId" IS NULL THEN 0 ELSE 1 END + CASE WHEN "ShareId" IS NULL THEN 0 ELSE 1 END = 1"""));
        });
        modelBuilder.Entity<CampaignAllocationPlan>().HasOne<CampaignOperation>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.OperationId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<CampaignAllocationPlan>().HasOne<EvidenceDocument>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.ReversalEvidenceId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<CampaignAllocationPlan>().Property(x => x.Revision).IsConcurrencyToken();
        modelBuilder.Entity<QurbaniShareGroup>(b =>
        {
            b.HasAlternateKey(x => new { x.TenantId, x.Id });
            b.Property(x => x.Revision).IsConcurrencyToken();
            b.Property(x => x.Name).HasMaxLength(120);
            b.ToTable(t => t.HasCheckConstraint("CK_QurbaniShareGroup_Capacity", "\"Capacity\" > 0"));
        });
        modelBuilder.Entity<QurbaniRecord>().HasAlternateKey(x => new { x.TenantId, x.Id });
        modelBuilder.Entity<QurbaniShareGroupMember>(b =>
        {
            b.HasOne(x => x.Record).WithMany().HasForeignKey(x => new { x.TenantId, x.QurbaniRecordId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<QurbaniShareGroup>().WithMany(x => x.Members).HasForeignKey(x => new { x.TenantId, x.GroupId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            b.HasIndex(x => new { x.TenantId, x.QurbaniRecordId, x.ShareNumber }).IsUnique();
            b.ToTable(t => t.HasCheckConstraint("CK_QurbaniShareGroupMember_Number", "\"ShareNumber\" > 0"));
        });
        modelBuilder.Entity<CampaignAllocationItem>(b =>
        {
            b.HasOne<CampaignAllocationPlan>().WithMany().HasForeignKey(x => new { x.TenantId, x.OperationId, x.PlanId })
                .HasPrincipalKey(x => new { x.TenantId, x.OperationId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<CampaignShare>().WithMany().HasForeignKey(x => new { x.TenantId, x.ShareId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<CampaignAnimalSlot>().WithMany().HasForeignKey(x => new { x.TenantId, x.SlotId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            b.HasIndex(x => new { x.TenantId, x.PlanId, x.ShareId }).IsUnique();
            b.HasIndex(x => new { x.TenantId, x.PlanId, x.SlotId }).IsUnique();
            b.HasIndex(x => new { x.TenantId, x.ShareId }).IsUnique().HasFilter("\"Committed\"");
            b.HasIndex(x => new { x.TenantId, x.SlotId }).IsUnique().HasFilter("\"Committed\"");
            b.ToTable(t => t.HasCheckConstraint("CK_AllocationItem_Decision",
                """("SlotId" IS NOT NULL AND "AnimalRevision" IS NOT NULL AND "Issue" IS NULL) OR ("SlotId" IS NULL AND "Issue" IS NOT NULL AND NOT "Committed")"""));
        });
        modelBuilder.Entity<CampaignAnimalSlot>().HasIndex(x => new { x.TenantId, x.AnimalId, x.Number }).IsUnique();
        modelBuilder.Entity<CampaignAnimalGroup>().Property(x => x.Revision).IsConcurrencyToken();
        modelBuilder.Entity<CampaignAnimalGroup>().Property(x => x.Name).HasMaxLength(120);
        modelBuilder.Entity<CampaignGroupMember>().HasIndex(x => new { x.TenantId, x.GroupId, x.AnimalId }).IsUnique();
        modelBuilder.Entity<CampaignGroupMember>().HasIndex(x => new { x.TenantId, x.AnimalId }).IsUnique().HasFilter("\"Active\"");
        modelBuilder.Entity<CampaignAnimal>(b =>
        {
            b.Property(x => x.Tag).HasMaxLength(120);
            b.Property(x => x.Revision).IsConcurrencyToken();
            b.HasIndex(x => new { x.TenantId, x.OperationId, x.Tag }).IsUnique();
            b.HasOne<CampaignProduct>().WithMany().HasForeignKey(x => new { x.TenantId, x.OperationId, x.ProductId })
                .HasPrincipalKey(x => new { x.TenantId, x.OperationId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<CampaignSpeciesRule>().WithMany().HasForeignKey(x => new { x.TenantId, x.SpeciesRuleId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<OperationSite>().WithMany().HasForeignKey(x => new { x.TenantId, x.SiteId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<EvidenceDocument>().WithMany().HasForeignKey(x => new { x.TenantId, x.EvidenceId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<CampaignEvidenceReview>(b =>
        {
            b.Property(x=>x.Reference).HasMaxLength(120);
            b.Property(x=>x.Revision).IsConcurrencyToken();
            b.HasIndex(x=>new{x.TenantId,x.OperationId,x.Reference}).IsUnique();
            b.HasOne<CampaignOperation>().WithMany().HasForeignKey(x=>new{x.TenantId,x.OperationId}).HasPrincipalKey(x=>new{x.TenantId,x.Id}).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<EvidenceDocument>().WithMany().HasForeignKey(x=>new{x.TenantId,x.EvidenceId}).HasPrincipalKey(x=>new{x.TenantId,x.Id}).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<EvidenceDocument>().WithMany().HasForeignKey(x=>new{x.TenantId,x.ReviewEvidenceId}).HasPrincipalKey(x=>new{x.TenantId,x.Id}).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<CampaignSpeciesRule>(b =>
        {
            b.HasAlternateKey(x=>new{x.TenantId,x.Id});
            b.HasIndex(x=>new{x.TenantId,x.Species,x.Version}).IsUnique();
            b.Property(x=>x.Revision).IsConcurrencyToken();
            b.HasOne(x=>x.Evidence).WithMany().HasForeignKey(x=>new{x.TenantId,x.EvidenceId}).HasPrincipalKey(x=>new{x.TenantId,x.Id}).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<EvidenceDocument>().WithMany().HasForeignKey(x=>new{x.TenantId,x.ReviewEvidenceId}).HasPrincipalKey(x=>new{x.TenantId,x.Id}).OnDelete(DeleteBehavior.Restrict);
            b.ToTable(t=>t.HasCheckConstraint("CK_SpeciesRule_Capacity","\"CapacityUnitsPerRecord\" > 0 AND \"Version\" > 0"));
        });
        modelBuilder.Entity<CampaignProduct>().HasOne(x=>x.SpeciesRule).WithMany().HasForeignKey(x=>new{x.TenantId,x.SpeciesRuleId}).HasPrincipalKey(x=>new{x.TenantId,x.Id}).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<CampaignPrice>().HasOne(x=>x.SpeciesRule).WithMany().HasForeignKey(x=>new{x.TenantId,x.SpeciesRuleId}).HasPrincipalKey(x=>new{x.TenantId,x.Id}).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<CampaignPrice>().HasOne<EvidenceDocument>().WithMany().HasForeignKey(x=>new{x.TenantId,x.ApprovalEvidenceId}).HasPrincipalKey(x=>new{x.TenantId,x.Id}).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<CampaignPrice>().HasOne<EvidenceDocument>().WithMany().HasForeignKey(x=>new{x.TenantId,x.RetirementEvidenceId}).HasPrincipalKey(x=>new{x.TenantId,x.Id}).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<CampaignOrderLine>().HasOne(x=>x.SpeciesRule).WithMany().HasForeignKey(x=>new{x.TenantId,x.SpeciesRuleId}).HasPrincipalKey(x=>new{x.TenantId,x.Id}).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<CampaignOrderLine>().ToTable(t=>t.HasCheckConstraint("CK_OrderLine_RuleSnapshot","(\"SpeciesRuleId\" IS NULL AND \"RuleCapacitySnapshot\" IS NULL) OR (\"SpeciesRuleId\" IS NOT NULL AND \"RuleCapacitySnapshot\" IS NOT NULL AND \"RuleCapacitySnapshot\" > 0)"));
        modelBuilder.Entity<FieldDeliveryAttempt>().HasOne<OperationEvent>().WithMany().HasForeignKey(x => new { x.TenantId, x.EventId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<TelegramFieldTemplate>().HasIndex(x => new { x.TenantId, x.Kind, x.Locale, x.Version }).IsUnique();
        modelBuilder.Entity<TelegramFieldTemplate>().HasIndex(x => new { x.TenantId, x.Kind, x.Locale }).IsUnique().HasFilter("\"Active\"");
        modelBuilder.Entity<TelegramFieldTemplate>().Property(x => x.Revision).IsConcurrencyToken();
        modelBuilder.Entity<TelegramFieldUpdate>().HasIndex(x => new { x.TenantId, x.BotId, x.UpdateNumber }).IsUnique();
        modelBuilder.Entity<TelegramSettings>().HasIndex(x => x.TenantId).IsUnique();
        modelBuilder.Entity<TelegramSettings>().HasIndex(x => x.BotId).IsUnique();
        modelBuilder.Entity<CrmContact>().HasIndex(x => new { x.TenantId, x.TelegramUserId }).IsUnique();
        modelBuilder.Entity<TelegramVideo>().Property(x => x.Sha256).HasMaxLength(64);
        modelBuilder.Entity<TelegramVideo>().HasIndex(x => new { x.TenantId, x.TelegramUserId, x.Sha256 }).IsUnique();
        modelBuilder.Entity<TenantAccessProfile>().HasIndex(x => new { x.TenantId, x.UserId }).IsUnique();
        modelBuilder.Entity<RegulatoryForm>().Property(x => x.Status).IsConcurrencyToken();
        modelBuilder.Entity<RegulatoryFormField>().HasIndex(x => new { x.TenantId, x.FormId, x.Order }).IsUnique();
        modelBuilder.Entity<PrivacyRequest>().Property(x => x.Status).IsConcurrencyToken();
        modelBuilder.Entity<DisposalCase>().Property(x => x.Status).IsConcurrencyToken();
        modelBuilder.Entity<PostingAccount>().HasIndex(x => new { x.TenantId, x.Purpose }).IsUnique();
        modelBuilder.Entity<AccountingPeriod>().HasIndex(x => new { x.TenantId, x.Year }).IsUnique();
        modelBuilder.Entity<AccountingPeriod>().Property(x => x.ClosedAtUtc).IsConcurrencyToken();
        modelBuilder.Entity<BankStatement>().Property(x => x.ImportHash).HasMaxLength(64);
        modelBuilder.Entity<BankStatement>().HasIndex(x => new { x.TenantId, x.FinanceAccountId, x.ImportHash }).IsUnique();
        modelBuilder.Entity<BankStatementLine>().Property(x => x.Reference).HasMaxLength(256);
        modelBuilder.Entity<BankStatementLine>().HasIndex(x => new { x.TenantId, x.FinanceAccountId, x.Reference }).IsUnique();
        modelBuilder.Entity<BankStatementLine>().HasIndex(x => new { x.TenantId, x.MatchedCashflowId }).IsUnique();
        modelBuilder.Entity<BankStatementLine>().Property(x => x.MatchedCashflowId).IsConcurrencyToken();
        modelBuilder.Entity<GovernanceDecision>().Property(x => x.DecisionNumber).HasMaxLength(150);
        modelBuilder.Entity<GovernanceDecision>().HasIndex(x => new { x.TenantId, x.MeetingId, x.DecisionNumber }).IsUnique();
        modelBuilder.Entity<RegisterEntry>().HasIndex(x => new { x.TenantId, x.BookId, x.Sequence }).IsUnique();
        modelBuilder.Entity<Member>().Property(x => x.MembershipStatus).HasDefaultValue(MembershipStatus.Active).IsConcurrencyToken();
        modelBuilder.Entity<TransferReference>().HasOne<FinanceAccount>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.AccountId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<TransferReference>().Property(x => x.Amount).HasPrecision(18, 2);
        modelBuilder.Entity<AddressDirectoryBranch>().HasKey(b => new { b.CountryCode, b.Level, b.ParentId });
        modelBuilder.Entity<AddressDirectoryBranch>().Property(b => b.CountryCode).HasMaxLength(2);
        modelBuilder.Entity<BankDefinition>().Property(b => b.Name).HasMaxLength(150);
        modelBuilder.Entity<BankDefinition>().Property(b => b.NameKey).HasMaxLength(200);
        modelBuilder.Entity<BankDefinition>().Property(b => b.CountryCode).HasMaxLength(2);
        modelBuilder.Entity<BankDefinition>().HasIndex(b => new { b.CountryCode, b.NameKey }).IsUnique();
        modelBuilder.Entity<BankDefinition>().HasIndex(b => b.NameKey).IsUnique().HasFilter("\"CountryCode\" IS NULL");
        modelBuilder.Entity<BankDefinition>().Property(b => b.Revision).IsConcurrencyToken();
        modelBuilder.Entity<FinanceAccount>().HasOne(a => a.Bank).WithMany().HasForeignKey(a => a.BankId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<FinanceAccount>().Property(x => x.Name).HasMaxLength(150);
        modelBuilder.Entity<FinanceAccount>().HasIndex(x => new { x.TenantId, x.Name }).IsUnique();
        modelBuilder.Entity<ExternalReceipt>().Property(x => x.OfficialNumber).HasMaxLength(150);
        modelBuilder.Entity<ExternalReceipt>().HasIndex(x => new { x.TenantId, x.OfficialNumber }).IsUnique();
        modelBuilder.Entity<ExternalReceiptLine>().HasIndex(x => new { x.TenantId, x.CashflowEntryId }).IsUnique();
        modelBuilder.Entity<CashflowEntry>().Property(x => x.PaymentReference).HasMaxLength(256);
        modelBuilder.Entity<CashflowEntry>().Property(x => x.PaymentAccount).HasMaxLength(256);
        modelBuilder.Entity<CashflowEntry>().HasIndex(x => new { x.TenantId, x.PaymentAccount, x.PaymentReference }).IsUnique();
        modelBuilder.Entity<CashflowEntry>().Property(x => x.Status).IsConcurrencyToken();
        modelBuilder.Entity<Donation>().Property(x => x.Status).IsConcurrencyToken();
        modelBuilder.Entity<PrivacyDocument>().HasIndex(x => new { x.TenantId, x.Kind, x.Title, x.Version }).IsUnique();
        modelBuilder.Entity<PrivacyDocument>().Property(x => x.Title).HasMaxLength(150);
        modelBuilder.Entity<PrivacyDocument>().Property(x => x.Version).HasMaxLength(40);
        modelBuilder.Entity<ComplianceRecord>().Property(x => x.Status).IsConcurrencyToken();
        // --- Tum entity tiplerine provider-bagimsiz konvansiyonlar (DRY) ---
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            foreach (var property in entityType.GetProperties())
            {
                var clrType = Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType;
                if (clrType.IsEnum)
                    modelBuilder.Entity(entityType.ClrType).Property(property.Name).HasConversion<string>().HasMaxLength(64);
                else if (clrType == typeof(decimal))
                    modelBuilder.Entity(entityType.ClrType).Property(property.Name).HasPrecision(18, 2);
            }
        }

        // --- TenantEntity'lere TenantId index + global query filter ---
        foreach (var entityType in modelBuilder.Model.GetEntityTypes()
                     .Where(t => typeof(TenantEntity).IsAssignableFrom(t.ClrType)).ToList())
        {
            var method = typeof(DernekDbContext)
                .GetMethod(nameof(ConfigureTenantEntity), System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
                .MakeGenericMethod(entityType.ClrType);
            method.Invoke(this, [modelBuilder]);
        }
    }

    private void ConfigureTenantEntity<TEntity>(ModelBuilder modelBuilder) where TEntity : TenantEntity
    {
        modelBuilder.Entity<TEntity>().HasIndex(e => e.TenantId);
        modelBuilder.Entity<TEntity>().HasIndex(e => new { e.TenantId, e.CreatedAtUtc });
        // _tenantContext alani sorgu cevirisinde parametreye donusur; degeri her calistirmada guncellenir.
        Expression<Func<TEntity, bool>> filter = e =>
            _tenantContext.TenantId == null || e.TenantId == _tenantContext.TenantId;
        modelBuilder.Entity<TEntity>().HasQueryFilter(filter);
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        Stamp();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        Stamp();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void Stamp()
    {
        var now = DateTime.UtcNow;
        foreach (var entry in ChangeTracker.Entries<TenantEntity>())
        {
            if (entry.State == EntityState.Added && entry.Entity.TenantId == Guid.Empty && _tenantContext.TenantId.HasValue)
                entry.Entity.TenantId = _tenantContext.TenantId.Value;
        }
        foreach (var entry in ChangeTracker.Entries<BaseEntity>())
        {
            if (entry.State == EntityState.Added && entry.Entity.CreatedAtUtc == default)
                entry.Entity.CreatedAtUtc = now;
            if (entry.State is EntityState.Added or EntityState.Modified)
                entry.Entity.UpdatedAtUtc = now;
        }
    }
}
