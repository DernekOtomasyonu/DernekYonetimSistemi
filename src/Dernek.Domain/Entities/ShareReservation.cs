namespace Dernek.Domain.Entities;

// Finans ve belge durumlarının idari sicilidir; fiziksel işlem talimatı değildir.
public enum CampaignShareStatus { Draft, Reserved, Funded, Eligible, Cancelled, FundingIssue }
public enum CapacityReservationStatus { Active, Converted, Released, Expired }
public sealed class CapacityReservation : TenantEntity
{
    public Guid OrderId { get; set; }
    public Guid OrderLineId { get; set; }
    public CampaignOrderLine OrderLine { get; set; } = null!;
    public Guid OperationId { get; set; }
    public Guid ProductId { get; set; }
    public CampaignProduct Product { get; set; } = null!;
    public Guid CommandId { get; set; }
    public int RequestedTtlMinutes { get; set; }
    public int Units { get; set; }
    public DateTime ExpiresAtUtc { get; set; }
    public CapacityReservationStatus Status { get; set; }
    public Guid CreatedBy { get; set; }
    public DateTime? ReleasedAtUtc { get; set; }
    public string? ReleaseReason { get; set; }
    public Guid Revision { get; set; } = Guid.NewGuid();
}
public sealed class CampaignShareEvent : TenantEntity
{
    public Guid OrderId { get; set; }
    public Guid ShareId { get; set; }
    public CampaignShare Share { get; set; } = null!;
    public Guid ChangeId { get; set; }
    public CampaignShareStatus? PreviousStatus { get; set; }
    public CampaignShareStatus NewStatus { get; set; }
    public Guid ActorId { get; set; }
    public string Reason { get; set; } = "";
}
