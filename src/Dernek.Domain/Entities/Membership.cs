using Dernek.Common.Enums;

namespace Dernek.Domain.Entities;

public enum MembershipStatus
{
    /// <summary>Aktif üyelik.</summary>
    Active,
    /// <summary>Yönetim kurulu kararı bekleyen başvuru.</summary>
    PendingApplication,
    /// <summary>Reddedilmiş başvuru.</summary>
    Rejected,
    /// <summary>Sona eren üyelik.</summary>
    Terminated
}

public class Member : TenantEntity
{
    public MembershipStatus MembershipStatus { get; set; } = MembershipStatus.Active;
    public DateTime? ApplicationDateUtc { get; set; }
    public Guid? ApplicationDocumentId { get; set; }
    public Guid? ApplicationRecordedByUserId { get; set; }
    public Guid? DecisionDocumentId { get; set; }
    public Guid? DecisionByUserId { get; set; }
    public DateTime? EndedAtUtc { get; set; }
    public string? LifecycleReason { get; set; }
    public Guid? TerminationDocumentId { get; set; }
    public Guid? NoticeDocumentId { get; set; }
    public DateTime? NoticeDateUtc { get; set; }
    public string FullName { get; set; } = "";
    public string Email { get; set; } = "";
    public string Phone { get; set; } = "";
    public MemberType MemberType { get; set; } = MemberType.Individual;
    public string Branch { get; set; } = "";
    public DuesStatus DuesStatus { get; set; } = DuesStatus.Pending;
    public decimal AnnualDuesAmount { get; set; }
    public CurrencyCode Currency { get; set; } = CurrencyCode.TRY;
    public DateTime JoinedDate { get; set; }
    public DateTime LastPaymentDate { get; set; }
    public bool VotingEligible { get; set; }
    public string? TcOrTaxId { get; set; }
    public DateTime? BirthDate { get; set; }
    public string? Nationality { get; set; }
    public string? Profession { get; set; }
    public string? City { get; set; }
    public string? District { get; set; }
    public string? Address { get; set; }
    public string? Commission { get; set; }
    public DuesPeriod DuesPeriod { get; set; } = DuesPeriod.Annual;
    public string? BoardDecisionNo { get; set; }
    public DateTime? BoardDecisionDate { get; set; }
    public string? ReferenceMember { get; set; }
    public bool KvkkConsent { get; set; }
    public bool BylawConsent { get; set; }
    public bool DigitalNoticeConsent { get; set; }
}

public class Donor : TenantEntity
{
    public Guid Revision { get; set; } = Guid.NewGuid();
    public string? CreationHash { get; set; }
    /// <summary>Bağışçı ile aynı dernekteki üye sicili arasındaki doğrulanmış bağlantı.</summary>
    public Guid? MemberId { get; set; }
    public string Name { get; set; } = "";
    // Eski otomatik kayıtların yer tutucuları yeni bağışçı olarak seçilemez.
    public static bool IsLegacyPlaceholder(string name) => name is "Proje Destekçisi" or "Sabit Fon Destekçisi" or "Esnek Fon Destekçisi";
    public string Type { get; set; } = "Bireysel"; // Bireysel | Kurumsal | Uluslararasi Fon
    public string Tier { get; set; } = "Düzenli";     // Ana Bagisci | Düzenli | Tek Seferlik
    public decimal TotalDonatedTry { get; set; }
    public int DonationCount { get; set; }
    public DateTime LastDonationDate { get; set; }
    public string? PreferredCampaign { get; set; }
    /// <summary>Eski kayıtlardaki genel onay bayrağı; yeni aydınlatma ve iletişim tercihleri ayrı izlenir.</summary>
    public bool ConsentKvkk { get; set; }
    public string? IdentityNumber { get; set; }
    public string? ContactPhone { get; set; }
    public string? ContactEmail { get; set; }
    public string? Country { get; set; }
    public string? City { get; set; }
    public string? District { get; set; }
    public string? Address { get; set; }
    public string? TaxOffice { get; set; }
    public string? ContactPerson { get; set; }
    public DateTime? PrivacyNoticeProvidedAtUtc { get; set; }
    public string? PrivacyNoticeReference { get; set; }
    public string? PrivacyNoticeMethod { get; set; }
    public bool EmailCommunicationConsent { get; set; }
    public bool SmsCommunicationConsent { get; set; }
    public DateTime? EmailConsentUpdatedAtUtc { get; set; }
    public DateTime? SmsConsentUpdatedAtUtc { get; set; }
    public string? CommunicationConsentReference { get; set; }
    public string? CommunicationConsentMethod { get; set; }
    public Guid? RegisteredByUserId { get; set; }
    public string? RegisteredByName { get; set; }
}

public class Branch : TenantEntity
{
    public string Name { get; set; } = "";
    public string City { get; set; } = "";
    public string Country { get; set; } = "Türkiye";
    public BranchType Type { get; set; } = BranchType.Branch;
    public string Manager { get; set; } = "";
    public int MemberCount { get; set; }
    public decimal MonthlyBudgetTry { get; set; }
    public BranchStatus Status { get; set; } = BranchStatus.Active;
}
