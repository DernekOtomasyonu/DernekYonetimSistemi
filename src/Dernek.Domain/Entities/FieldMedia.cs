namespace Dernek.Domain.Entities;

public enum FieldMediaState { Uploading, Queued, Processing, Review, Published, Rejected, Withdrawn, Failed, PrivacyApproved }

public sealed class FieldMedia : TenantEntity
{
    public Guid TaskId { get; set; }
    public Guid GrantId { get; set; }
    public long ExpectedBytes { get; set; }
    public string ExpectedHash { get; set; } = "";
    public string Mime { get; set; } = "";
    public DateTime ExpiryUtc { get; set; }
    public FieldMediaState State { get; set; }
    public Guid? LeaseId { get; set; }
    public DateTime? LeaseUntilUtc { get; set; }
    public Guid? PrivacyReviewerId { get; set; }
    public Guid? PrivacyEvidenceId { get; set; }
    public Guid? ReviewEvidenceId { get; set; }
    public Guid? ReviewedBy { get; set; }
    public DateTime? ReviewedAtUtc { get; set; }
    public string? Issue { get; set; }
    public Guid Revision { get; set; } = Guid.NewGuid();
}
public sealed class FieldMediaDecision : TenantEntity
{
    public Guid MediaId { get; set; }
    public Guid ActorId { get; set; }
    public Guid EvidenceId { get; set; }
    public FieldMediaState PreviousState { get; set; }
    public FieldMediaState Decision { get; set; }
    public Guid InputRevision { get; set; }
}

public sealed class FieldMediaPart : TenantEntity
{
    public Guid MediaId { get; set; }
    public int Number { get; set; }
    public string Hash { get; set; } = "";
    public byte[] Bytes { get; set; } = [];
}
public sealed class FieldMediaFile : TenantEntity
{
    public Guid MediaId { get; set; }
    public string Mime { get; set; } = "";
    public string Hash { get; set; } = "";
    public byte[] Bytes { get; set; } = [];
}
public sealed class FieldMediaShare : TenantEntity
{
    public Guid MediaId { get; set; }
    public Guid ShareId { get; set; }
}
