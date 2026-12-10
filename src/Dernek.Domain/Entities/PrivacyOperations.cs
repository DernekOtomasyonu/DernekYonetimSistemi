namespace Dernek.Domain.Entities;

public enum PrivacyRequestKind
{
    /// <summary>Bilgi ve erişim.</summary>
    Access,
    /// <summary>Düzeltme.</summary>
    Correction,
    /// <summary>Silme veya imha değerlendirmesi.</summary>
    Erasure,
    /// <summary>İtiraz.</summary>
    Objection,
    /// <summary>Diğer kanuni hak.</summary>
    Other
}
public enum PrivacyRequestStatus
{
    /// <summary>Alındı.</summary>
    Received,
    /// <summary>Kimlik ve yetki kontrol edildi.</summary>
    Verified,
    /// <summary>Yanıt kaydedildi.</summary>
    Replied
}
public sealed class PrivacyRequest : TenantEntity
{
    public PrivacyRequestKind Kind { get; set; }
    public PrivacyRequestStatus Status { get; set; }
    public Guid? MemberId { get; set; }
    public Guid? DonorId { get; set; }
    public string? ExternalSubjectReference { get; set; }
    public string RequestSummary { get; set; } = "";
    public DateTime ReceivedDateUtc { get; set; }
    public DateTime DueDateUtc { get; set; }
    public Guid RequestEvidenceId { get; set; }
    public Guid? IdentityVerificationEvidenceId { get; set; }
    public Guid RecordedByUserId { get; set; }
    public Guid? VerifiedByUserId { get; set; }
    public Guid? ResponseEvidenceId { get; set; }
    public string? ResponseMethod { get; set; }
    public string? DecisionReason { get; set; }
    public bool? Accepted { get; set; }
    public DateTime? RepliedDateUtc { get; set; }
}
public enum RetentionScope
{
    /// <summary>Üyenin isteğe bağlı iletişim ve profil bilgileri.</summary>
    MemberContact,
    /// <summary>Bağışçının isteğe bağlı iletişim tercihleri ve iletişim bilgileri.</summary>
    DonorContact
}
public sealed class RetentionRule : TenantEntity
{
    public RetentionScope Scope { get; set; }
    public string Title { get; set; } = "";
    public string LegalBasis { get; set; } = "";
    public int RetainMonths { get; set; }
    public int ReviewIntervalMonths { get; set; }
    public Guid PolicyEvidenceId { get; set; }
    public Guid PublishedByUserId { get; set; }
}
public enum DisposalStatus
{
    /// <summary>İnceleme bekliyor.</summary>
    Pending,
    /// <summary>İnceleme sonucu işlem onaylandı.</summary>
    Approved,
    /// <summary>İşlem durduruldu.</summary>
    Blocked,
    /// <summary>Belirlenen alanlar temizlendi.</summary>
    Executed
}
public sealed class DisposalCase : TenantEntity
{
    public Guid RuleId { get; set; }
    public Guid? MemberId { get; set; }
    public Guid? DonorId { get; set; }
    public DateTime TriggerDateUtc { get; set; }
    public DateTime EligibleDateUtc { get; set; }
    public Guid BasisEndedEvidenceId { get; set; }
    public DisposalStatus Status { get; set; }
    public Guid CreatedByUserId { get; set; }
    public Guid? ReviewedByUserId { get; set; }
    public string? ReviewReason { get; set; }
    public Guid? ReviewEvidenceId { get; set; }
    public DateTime? ExecutedAtUtc { get; set; }
    public Guid? ExecutedByUserId { get; set; }
    public string? RemovedFieldNames { get; set; }
}
