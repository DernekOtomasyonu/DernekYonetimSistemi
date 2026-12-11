namespace Dernek.Domain.Entities;

public enum FieldTaskState { Draft, Assigned, Accepted, Started, Submitted, Approved, NeedsCorrection, Cancelled }

public sealed class OperationFieldTask : TenantEntity
{
    public Guid OperationId { get; set; }
    public Guid? PlanId { get; set; }
    public Guid? AnimalId { get; set; }
    public Guid? WaterStageId { get; set; }
    public Guid SiteId { get; set; }
    public Guid? GrantId { get; set; }
    public Guid CreatedBy { get; set; }
    public Guid? LocationBasisId { get; set; }
    public string Title { get; set; } = "";
    public DateTime DueUtc { get; set; }
    public FieldTaskState State { get; set; }
    public Guid Revision { get; set; } = Guid.NewGuid();
}

public sealed class OperationTaskEvent : TenantEntity
{
    public Guid TaskId { get; set; }
    public Guid? GrantId { get; set; }
    public Guid ActorId { get; set; }
    public FieldTaskState State { get; set; }
    public Guid InputRevision { get; set; }
    public Guid? EvidenceId { get; set; }
    public string Note { get; set; } = "";
    public int? LatitudeE5 { get; set; }
    public int? LongitudeE5 { get; set; }
    public DateTime? ClientUtc { get; set; }
}
