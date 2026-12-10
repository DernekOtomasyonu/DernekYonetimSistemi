namespace Dernek.Domain.Entities;

/// <summary>Mevzuat süreçleri için ayrı kayıt türleri.</summary>
public enum ComplianceKind
{
    /// <summary>Tahsilat yetkisi.</summary>
    CollectionAuthority,
    /// <summary>Yönetim kurulu kararı.</summary>
    BoardDecision,
    /// <summary>Genel kurul tutanağı.</summary>
    GeneralAssembly,
    /// <summary>Üyelik başvurusu veya sona erme bildirimi.</summary>
    MembershipNotice,
    /// <summary>Resmî defter ve tasdik bilgisi.</summary>
    OfficialRegister,
    /// <summary>Yıllık beyanname.</summary>
    AnnualDeclaration,
    /// <summary>Yardım toplama izni.</summary>
    CollectionPermit,
    /// <summary>Yurt dışı yardım bildirimi.</summary>
    ForeignAidNotice,
    /// <summary>İç denetim bulgusu.</summary>
    AuditFinding,
    /// <summary>Harcama belgesi.</summary>
    ExpenseEvidence,
    /// <summary>Kişisel veri ilgili kişi başvurusu.</summary>
    DataSubjectRequest,
    /// <summary>Bağış ve işlem risk incelemesi.</summary>
    RiskReview,
    /// <summary>Denetim düzeltici faaliyet kaydı.</summary>
    CorrectiveAction,
    /// <summary>Kişisel veri saklama ve imha politikası.</summary>
    RetentionPolicy,
    /// <summary>Veri işleme envanteri.</summary>
    DataProcessingInventory,
    /// <summary>Taşınmaz / tesis izin ve kayıtları.</summary>
    FacilityRecord,
    /// <summary>İktisadi işletme / sandık kayıtları.</summary>
    CommercialActivity,
    /// <summary>Tüzük değişikliği ve bildirim kaydı.</summary>
    BylawChange
}
public enum ComplianceStatus
{
    /// <summary>Hazırlanıyor.</summary>
    Draft,
    /// <summary>İnceleme bekliyor.</summary>
    UnderReview,
    /// <summary>Kanıtla tamamlandı.</summary>
    Completed
}
public enum ReviewOutcome
{
    /// <summary>Kanıt incelendi ve uygun bulundu.</summary>
    Verified,
    /// <summary>Eksiklik veya uygunsuzluk bulundu.</summary>
    Nonconforming,
    /// <summary>İlgili dernek için uygulanabilir değil.</summary>
    NotApplicable
}
public class ComplianceRecord : TenantEntity
{
    public ComplianceKind Kind { get; set; }
    public string Title { get; set; } = "";
    public string SubjectReference { get; set; } = "";
    public string ResponsiblePerson { get; set; } = "";
    public string Details { get; set; } = "";
    public DateTime DueDateUtc { get; set; }
    public ComplianceStatus Status { get; set; }
    public ReviewOutcome? ReviewOutcome { get; set; }
    public string? ReviewNotes { get; set; }
    public Guid? RelatedRecordId { get; set; }
    public string? EvidenceReference { get; set; }
    public Guid CreatedByUserId { get; set; }
    public Guid? ReviewedByUserId { get; set; }
    public DateTime? CompletedAtUtc { get; set; }
}
public enum PrivacyDocumentKind
{
    /// <summary>Aydınlatma metni.</summary>
    Notice,
    /// <summary>Açık rıza metni.</summary>
    Consent
}
public enum PrivacyConsentScope
{
    /// <summary>Başka belirli işleme amacı.</summary>
    Other,
    /// <summary>E-posta iletişim izni.</summary>
    Email,
    /// <summary>SMS iletişim izni.</summary>
    Sms
}
public class PrivacyDocument : TenantEntity
{
    public PrivacyDocumentKind Kind { get; set; }
    public string Title { get; set; } = "";
    public string Version { get; set; } = "";
    public string Purpose { get; set; } = "";
    public string LegalBasis { get; set; } = "";
    public string Controller { get; set; } = "";
    public string CollectionMethod { get; set; } = "";
    public string DataCategories { get; set; } = "";
    public string Recipients { get; set; } = "";
    public string RightsAndApplicationChannel { get; set; } = "";
    public PrivacyConsentScope? ConsentScope { get; set; }
    public string Content { get; set; } = "";
    public Guid PublishedByUserId { get; set; }
}
public class PrivacyEvent : TenantEntity
{
    public Guid DocumentId { get; set; }
    public Guid? MemberId { get; set; }
    public Guid? DonorId { get; set; }
    public bool? ConsentGranted { get; set; }
    public string Method { get; set; } = "";
    public string EvidenceReference { get; set; } = "";
    public Guid? EvidenceDocumentId { get; set; }
    public DateTime OccurredAtUtc { get; set; }
    public Guid RecordedByUserId { get; set; }
}

/// <summary>Belge arşivinde özgün içerik ve bütünlük özeti saklanır.</summary>
public class EvidenceDocument : TenantEntity
{
    public string Title { get; set; } = "";
    public string FileName { get; set; } = "";
    public string ContentType { get; set; } = "";
    public byte[] Content { get; set; } = [];
    public string Sha256 { get; set; } = "";
    public long Size { get; set; }
    public Guid UploadedByUserId { get; set; }
}
