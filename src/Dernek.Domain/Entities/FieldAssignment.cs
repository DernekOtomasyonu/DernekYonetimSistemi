namespace Dernek.Domain.Entities;

public sealed class OperationFieldTeam : TenantEntity
{
    public Guid OrganizationTeamId { get; set; }
    public Guid OperationId { get; set; }
    public Guid SiteId { get; set; }
    public int Capacity { get; set; }
    public Guid CreatedBy { get; set; }
}

public sealed class FieldStaffGrant : TenantEntity
{
    public Guid StaffId { get; set; }
    public Guid FieldTeamId { get; set; }
    public Guid OperationId { get; set; }
    public Guid SiteId { get; set; }
    public Guid EvidenceId { get; set; }
    public Guid IssuedBy { get; set; }
    public long ExpectedTelegramId { get; set; }
    public string InviteHash { get; set; } = "";
    public string? ProtectedInvite { get; set; }
    public DateTime ExpiresAtUtc { get; set; }
    public DateTime? VerifiedAtUtc { get; set; }
    public DateTime? RevokedAtUtc { get; set; }
    public Guid? RevokedBy { get; set; }
    public string? RevocationReason { get; set; }
    public string Locale { get; set; } = "tr";
    public bool Lead { get; set; }
    public Guid Revision { get; set; } = Guid.NewGuid();
}
