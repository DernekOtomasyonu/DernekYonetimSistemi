namespace Dernek.Domain.Entities;

public enum RegisterKind
{
    /// <summary>Üye kayıt defteri.</summary>
    Members,
    /// <summary>Karar defteri.</summary>
    Decisions,
    /// <summary>Evrak kayıt defteri.</summary>
    Correspondence,
    /// <summary>Demirbaş defteri.</summary>
    Assets,
    /// <summary>İşletme hesabı defteri.</summary>
    OperatingAccounts,
    /// <summary>Yevmiye defteri.</summary>
    Journal,
    /// <summary>Büyük defter.</summary>
    GeneralLedger,
    /// <summary>Alındı belgesi kayıtları.</summary>
    ReceiptRegister
}
public sealed class RegisterBook : TenantEntity
{
    public RegisterKind Kind { get; set; }
    public string Title { get; set; } = "";
    public int Year { get; set; }
    public string CertificationNumber { get; set; } = "";
    public DateTime CertificationDateUtc { get; set; }
    public Guid CertificationEvidenceId { get; set; }
    public DateTime? ClosedAtUtc { get; set; }
    public Guid? ClosingEvidenceId { get; set; }
}
public sealed class RegisterEntry : TenantEntity
{
    public Guid BookId { get; set; }
    public int Sequence { get; set; }
    public DateTime EntryDateUtc { get; set; }
    public string Reference { get; set; } = "";
    public string Description { get; set; } = "";
    public Guid EvidenceDocumentId { get; set; }
    public Guid RecordedByUserId { get; set; }
}
