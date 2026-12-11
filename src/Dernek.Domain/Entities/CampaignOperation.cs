namespace Dernek.Domain.Entities;

// Yardım organizasyonunun türü.
public enum CampaignAidKind { Qurbani, WaterWell, Other }
// Taslak, onaylanmış ve kapatılmış organizasyon.
public enum CampaignOperationStatus { Draft, Active, Closed }

public sealed class CampaignOperation : TenantEntity
{
    // Oluşturma komutunun değişmez özeti; eski kayıtlarda bilinmediği için null.
    public string? CreationHash { get; set; }
    public Guid? RegionId { get; set; }
    public OperationRegion? Region { get; set; }
    public Guid? SeasonId { get; set; }
    public CampaignSeason? Season { get; set; }
    public Guid CampaignId { get; set; }
    public Campaign Campaign { get; set; } = null!;
    public CampaignAidKind AidKind { get; set; }
    public DateTime StartUtc { get; set; }
    public DateTime EndUtc { get; set; }
    public int? CapacityUnits { get; set; }
    public CampaignOperationStatus Status { get; set; }
    public Guid CreatedBy { get; set; }
    public Guid? ApprovedBy { get; set; }
    public DateTime? ApprovedAtUtc { get; set; }
    public Guid? ApprovalEvidenceId { get; set; }
    public string? CloseReason { get; set; }
    public Guid Revision { get; set; } = Guid.NewGuid();
}

// Kampanyaların idari dönemleri.
public enum CampaignSeasonStatus { Draft, Active, Closed }
public sealed class CampaignSeason : TenantEntity
{
    public string Name { get; set; } = "";
    public DateTime StartUtc { get; set; }
    public DateTime EndUtc { get; set; }
    public CampaignSeasonStatus Status { get; set; }
    public Guid CreatedBy { get; set; }
    public Guid Revision { get; set; } = Guid.NewGuid();
}

// Bağış kataloğunda sabit pay, tam proje veya serbest katkı seçenekleri.
public enum CampaignProductKind { FixedContribution, FullProject, FlexibleContribution }
public sealed class CampaignProduct : TenantEntity
{
    public Guid OperationId { get; set; }
    public CampaignOperation Operation { get; set; } = null!;
    public string Title { get; set; } = "";
    public CampaignProductKind Kind { get; set; }
    public int? CapacityUnits { get; set; }
    public Guid? SpeciesRuleId { get; set; }
    public CampaignSpeciesRule? SpeciesRule { get; set; }
    public bool Enabled { get; set; } = true;
    public Guid Revision { get; set; } = Guid.NewGuid();
}

// Fiyat sürümleri geçmiş satış kayıtları için değişmeden korunur.
public enum CampaignPriceStatus { Draft, Published, Retired }
public sealed class CampaignPrice : TenantEntity
{
    public Guid ProductId { get; set; }
    public CampaignProduct Product { get; set; } = null!;
    public Guid? SpeciesRuleId { get; set; }
    public CampaignSpeciesRule? SpeciesRule { get; set; }
    public Guid? ApprovalEvidenceId { get; set; }
    public Guid? RetirementEvidenceId { get; set; }
    public Guid? RetiredBy { get; set; }
    public DateTime? RetiredAtUtc { get; set; }
    public Dernek.Common.Enums.CurrencyCode Currency { get; set; }
    public decimal Amount { get; set; }
    public DateTime StartUtc { get; set; }
    public DateTime EndUtc { get; set; }
    public CampaignPriceStatus Status { get; set; }
    public Guid CreatedBy { get; set; }
    public Guid? ApprovedBy { get; set; }
    public Guid Revision { get; set; } = Guid.NewGuid();
}

// Derneğe ait konum sicili. Üst bölge ve ülke oluşturulduktan sonra değiştirilmez.
public sealed class OperationRegion : TenantEntity
{
    public string CountryCode { get; set; } = "";
    public Guid? ParentId { get; set; }
    public OperationRegion? Parent { get; set; }
    public string Name { get; set; } = "";
    public string NormalizedPath { get; set; } = "";
    public string TimeZoneId { get; set; } = "UTC";
}

// Saha konumu için dernek, bölge ve isteğe bağlı ERP şube bağlantısı.
public sealed class OperationSite : TenantEntity
{
    public Guid RegionId { get; set; }
    public OperationRegion Region { get; set; } = null!;
    public Guid? BranchId { get; set; }
    public Branch? Branch { get; set; }
    public string Name { get; set; } = "";
    public string NormalizedName { get; set; } = "";
    public string TimeZoneId { get; set; } = "UTC";
    public bool Active { get; set; } = true;
    public Guid Revision { get; set; } = Guid.NewGuid();
}

// Dış çağrılardan önce aynı transaction içinde kaydedilen operasyon olayları.
public enum OperationEventKind { CampaignCreated, CampaignUpdated, CampaignApproved, CampaignClosed, SiteCreated, SiteStatusChanged, OrderCreated, OrderPaymentRecorded, OrderPaymentConfirmed, OrderCancelled, OrderRefundRequested, OrderRefundConfirmed, OrderRefundCancelled, ShareUnitsPrepared, ProxyCreated, ProxyReviewed, ProxyRevoked, ShareReserved, ShareReservationReleased, ShareReservationExpired, SpeciesRuleCreated, SpeciesRuleApproved, SpeciesRuleRetired, FieldTaskAssigned, FieldTaskReviewed, FieldTaskReminder, DonorInvitationQueued }
public sealed class OperationEvent : TenantEntity
{
    public Guid AggregateId { get; set; }
    public Guid Revision { get; set; }
    public OperationEventKind Kind { get; set; }
    public Guid ActorId { get; set; }
    public DateTime? ProcessedAtUtc { get; set; }
    public int Attempts { get; set; }
    public string? DeliveryStatus { get; set; }
    public DateTime? NextAttemptUtc { get; set; }
    public long? ProviderMessageId { get; set; }
}
