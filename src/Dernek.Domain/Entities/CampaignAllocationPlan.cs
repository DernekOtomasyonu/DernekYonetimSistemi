namespace Dernek.Domain.Entities;

public enum AllocationPlanStatus { Draft, Approved, Committed, Cancelled, ReversalRequested, Reversed }

public sealed class CampaignAllocationPlan : TenantEntity
{
    public Guid OperationId { get; set; }
    public Guid CreatedBy { get; set; }
    public Guid? ApprovedBy { get; set; }
    public Guid? ReversalRequestedBy { get; set; }
    public Guid? ReversalEvidenceId { get; set; }
    public string? ReversalReason { get; set; }
    public DateTime? ReversalRequestedAtUtc { get; set; }
    public Guid? ReversedBy { get; set; }
    public DateTime? ReversedAtUtc { get; set; }
    public Guid? CommittedBy { get; set; }
    public DateTime? ApprovedAtUtc { get; set; }
    public DateTime? CommittedAtUtc { get; set; }
    public AllocationPlanStatus Status { get; set; }
    public Guid Revision { get; set; } = Guid.NewGuid();
}

public sealed class CampaignAllocationItem : TenantEntity
{
    public Guid PlanId { get; set; }
    public Guid OperationId { get; set; }
    public Guid ShareId { get; set; }
    public Guid ShareRevision { get; set; }
    public int? DraftGroupNumber { get; set; }
    public Guid? SlotId { get; set; }
    public Guid? AnimalRevision { get; set; }
    public string? Issue { get; set; }
    public string? EditReason { get; set; }
    public bool Committed { get; set; }
}
