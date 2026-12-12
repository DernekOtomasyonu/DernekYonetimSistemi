namespace Dernek.Domain.Entities;

public sealed class OperationTrackingLabel : TenantEntity
{
    public Guid OperationId { get; set; }
    public Guid? AnimalId { get; set; }
    public Guid? GroupId { get; set; }
    public Guid? WaterProjectId { get; set; }
    public Guid? ShareId { get; set; }
    public Guid TargetRevision { get; set; }
    public string TokenHash { get; set; } = "";
    public string ProtectedValue { get; set; } = "";
    public Guid CreatedBy { get; set; }
    public Guid? RevokedBy { get; set; }
    public DateTime? RevokedAtUtc { get; set; }
    public string? RevocationReason { get; set; }
    public Guid Revision { get; set; } = Guid.NewGuid();
}
