using System.Linq.Expressions;
using Dernek.Data.Tenancy;
using Dernek.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Dernek.Data.Persistence;

/// <summary>
/// Provider-bagimsiz DbContext: PostgreSql ve SqlServer ayni model ile calisir.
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
    public DbSet<Member> Members => Set<Member>();
    public DbSet<Donor> Donors => Set<Donor>();
    public DbSet<Branch> Branches => Set<Branch>();
    public DbSet<CashflowEntry> CashflowEntries => Set<CashflowEntry>();
    public DbSet<Donation> Donations => Set<Donation>();
    public DbSet<ProjectEvent> ProjectEvents => Set<ProjectEvent>();
    public DbSet<Campaign> Campaigns => Set<Campaign>();
    public DbSet<QurbaniRecord> QurbaniRecords => Set<QurbaniRecord>();
    public DbSet<SocialAidTracking> SocialAidTrackings => Set<SocialAidTracking>();
    public DbSet<CashAid> CashAids => Set<CashAid>();
    public DbSet<InKindInventory> InKindInventory => Set<InKindInventory>();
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
