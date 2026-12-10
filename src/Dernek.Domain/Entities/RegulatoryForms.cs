namespace Dernek.Domain.Entities;

public enum RegulatoryFormKind
{
    /// <summary>Yıllık dernek beyannamesi için hazırlık föyü (EK-21).</summary>
    AnnualDeclaration,
    /// <summary>İşletme hesabı tablosu hazırlığı (EK-16).</summary>
    OperatingAccounts,
    /// <summary>Üye değişikliği bildirim hazırlığı.</summary>
    MembershipChange,
    /// <summary>Dernek organı değişikliği bildirim hazırlığı.</summary>
    GovernanceChange,
    /// <summary>Yurt dışı yardım bildirim hazırlığı.</summary>
    ForeignAid
}
public enum RegulatoryFormStatus
{
    /// <summary>Hazırlık aşaması.</summary>
    Draft,
    /// <summary>Yetkili incelemesi tamamlandı.</summary>
    Reviewed,
    /// <summary>Harici resmî gönderim kanıtı kaydedildi.</summary>
    SubmittedExternally
}
public sealed class RegulatoryForm : TenantEntity
{
    public RegulatoryFormKind Kind { get; set; }
    public RegulatoryFormStatus Status { get; set; }
    public int Year { get; set; }
    public string SubjectReference { get; set; } = "";
    public string SourceUrl { get; set; } = "";
    public Guid CreatedByUserId { get; set; }
    public Guid? ReviewedByUserId { get; set; }
    public Guid? ReviewEvidenceId { get; set; }
    public string? ExternalSubmissionReference { get; set; }
    public Guid? SubmissionEvidenceId { get; set; }
    public DateTime? SubmittedAtUtc { get; set; }
}
public sealed class RegulatoryFormField : TenantEntity
{
    public Guid FormId { get; set; }
    public int Order { get; set; }
    public string Label { get; set; } = "";
    public string? Value { get; set; }
    public string Provenance { get; set; } = "";
    public bool IsManual { get; set; }
    public Guid? EvidenceDocumentId { get; set; }
}
