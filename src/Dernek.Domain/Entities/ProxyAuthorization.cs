namespace Dernek.Domain.Entities;

// Yalnız sipariş birimi kimliği; tahsilat, fiziksel işlem veya operasyon uygunluğu anlamına gelmez.
public sealed class CampaignShare : TenantEntity
{
    public Guid OrderId { get; set; }
    public CampaignOrder Order { get; set; } = null!;
    public Guid OrderLineId { get; set; }
    public CampaignOrderLine OrderLine { get; set; } = null!;
    public int UnitNumber { get; set; }
    public CampaignShareStatus Status { get; set; }
    public Guid? ActiveProxyId { get; set; }
    public ProxyAuthorization? ActiveProxy { get; set; }
    public Guid Revision { get; set; } = Guid.NewGuid();
}
public enum ProxyAuthorizationKind { Written, DigitalDeclaration }
public enum ProxyAuthorizationStatus { Pending, Verified, Rejected, Revoked }
public sealed class ProxyAuthorization : TenantEntity
{
    public Guid OrderId { get; set; }
    public CampaignOrder Order { get; set; } = null!;
    public Guid EvidenceId { get; set; }
    public EvidenceDocument Evidence { get; set; } = null!;
    public string GrantorReference { get; set; } = "";
    public ProxyAuthorizationKind Kind { get; set; }
    public string ScopeText { get; set; } = "";
    public DateTime GrantedAtUtc { get; set; }
    public DateTime? ValidUntilUtc { get; set; }
    public ProxyAuthorizationStatus Status { get; set; }
    public Guid CreatedBy { get; set; }
    public string CreationHash { get; set; } = "";
    public Guid? ReviewedBy { get; set; }
    public DateTime? ReviewedAtUtc { get; set; }
    public Guid? ReviewEvidenceId { get; set; }
    public string? ReviewReason { get; set; }
    public Guid? RevokedBy { get; set; }
    public DateTime? RevokedAtUtc { get; set; }
    public string? RevocationReason { get; set; }
    public Guid? RevocationEvidenceId { get; set; }
    public Guid Revision { get; set; } = Guid.NewGuid();
}
public sealed class ProxyShare : TenantEntity
{
    public Guid OrderId { get; set; }
    public Guid ProxyId { get; set; }
    public ProxyAuthorization Proxy { get; set; } = null!;
    public Guid ShareId { get; set; }
    public CampaignShare Share { get; set; } = null!;
}
