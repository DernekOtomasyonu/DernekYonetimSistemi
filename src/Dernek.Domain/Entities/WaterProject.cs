using Dernek.Common.Enums;

namespace Dernek.Domain.Entities;
public enum WaterProjectStatus { Draft, Approved, Delivered, Closed }
public sealed class WaterProject : TenantEntity
{
    public Guid ProjectEventId { get; set; }
    public Guid OperationId { get; set; }
    public Guid SiteId { get; set; }
    public FundingModel Model { get; set; }
    public CurrencyCode Currency { get; set; }
    public decimal Target { get; set; }
    public int? FixedCapacity { get; set; }
    public Guid CreatedBy { get; set; }
    public WaterProjectStatus Status { get; set; }
    public Guid Revision { get; set; } = Guid.NewGuid();
}
public sealed class WaterProjectProduct : TenantEntity
{
    public Guid WaterProjectId { get; set; }
    public Guid OperationId { get; set; }
    public Guid ProductId { get; set; }
}
public sealed class WaterStage : TenantEntity
{
    public Guid WaterProjectId { get; set; }
    public Guid OperationId { get; set; }
    public Guid SiteId { get; set; }
    public string Title { get; set; } = "";
    public int Weight { get; set; }
    public Guid? PrerequisiteId { get; set; }
    public DateTime DueUtc { get; set; }
    public Guid CreatedBy { get; set; }
    public DateTime? ApprovedAtUtc { get; set; }
}
public sealed class WaterProjectDecision : TenantEntity
{
    public Guid WaterProjectId { get; set; }
    public WaterProjectStatus Status { get; set; }
    public Guid ActorId { get; set; }
    public Guid EvidenceId { get; set; }
    public string Note { get; set; } = "";
}
public sealed class FieldMediaWaterOrder : TenantEntity
{
    public Guid MediaId { get; set; }
    public Guid OrderId { get; set; }
}
