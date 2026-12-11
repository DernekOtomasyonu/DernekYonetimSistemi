namespace Dernek.Domain.Entities;

// Erişim talebi teslim edilmiş davet veya etkin oturum değildir.
public enum DonorAccessChannel { Email, Sms }
public enum DonorAccessRequestStatus { Prepared, Revoked }
public sealed class DonorAccessRequest : TenantEntity
{
    public Guid DonorId { get; set; }
    public Donor Donor { get; set; } = null!;
    public Guid EvidenceId { get; set; }
    public EvidenceDocument Evidence { get; set; } = null!;
    public DonorAccessChannel Channel { get; set; }
    public DonorAccessRequestStatus Status { get; set; }
    public string? InvitationHash { get; set; }
    public DateTime? InvitationExpiresUtc { get; set; }
    public DateTime? RedeemedAtUtc { get; set; }
    public string? SessionHash { get; set; }
    public DateTime? SessionExpiresUtc { get; set; }
    public Guid PreparedBy { get; set; }
    public Guid ContactRevision { get; set; }
    public DateTime? RevokedAtUtc { get; set; }
    public Guid? RevokedBy { get; set; }
    public Guid Revision { get; set; } = Guid.NewGuid();
}

// CRM sicili ilişkisidir; tek başına bağışçı portalı yetkisi vermez.
public sealed class DonorCrmLink : TenantEntity
{
    public Guid DonorId { get; set; }
    public Donor Donor { get; set; } = null!;
    public Guid CrmContactId { get; set; }
    public CrmContact CrmContact { get; set; } = null!;
    public Guid EvidenceId { get; set; }
    public EvidenceDocument Evidence { get; set; } = null!;
    public Guid LinkedBy { get; set; }
    public DateTime? RevokedAtUtc { get; set; }
    public Guid? RevokedBy { get; set; }
    public Guid Revision { get; set; } = Guid.NewGuid();
}
