namespace Dernek.Domain.Entities;

public sealed class CampaignAnimal : TenantEntity
{
    public Guid OperationId { get; set; }
    public Guid ProductId { get; set; }
    public Guid SpeciesRuleId { get; set; }
    public Guid SiteId { get; set; }
    public Guid EvidenceId { get; set; }
    public Guid CreatedBy { get; set; }
    public string? CreationHash { get; set; }
    public Guid? ReviewEvidenceId { get; set; }
    public Guid? ReviewerMandateId { get; set; }
    public Guid? ApprovedBy { get; set; }
    public DateTime? ApprovedAtUtc { get; set; }
    public int? CapacitySnapshot { get; set; }
    public bool Unavailable { get; set; }
    public string Tag { get; set; } = "";
    public Guid Revision { get; set; } = Guid.NewGuid();
}

public sealed class CampaignAnimalSlot : TenantEntity
{
    public Guid AnimalId { get; set; }
    public int Number { get; set; }
}

public sealed class CampaignAnimalGroup : TenantEntity
{
    public Guid OperationId { get; set; }
    public Guid SiteId { get; set; }
    public string? CreationHash { get; set; }
    public bool Cancelled { get; set; }
    public string Name { get; set; } = "";
    public Guid CreatedBy { get; set; }
    public Guid? ApprovedBy { get; set; }
    public DateTime? ApprovedAtUtc { get; set; }
    public Guid Revision { get; set; } = Guid.NewGuid();
}

public sealed class CampaignGroupMember : TenantEntity
{
    public Guid GroupId { get; set; }
    public Guid OperationId { get; set; }
    public Guid SiteId { get; set; }
    public Guid AnimalId { get; set; }
    public bool Active { get; set; }
}

public sealed class CampaignRegistryChange : TenantEntity
{
    public Guid ActorId { get; set; }
    public Guid AggregateId { get; set; }
    public Guid PreviousRevision { get; set; }
    public Guid ResultRevision { get; set; }
    public Guid? EvidenceId { get; set; }
    public string Action { get; set; } = "";
    public string Reason { get; set; } = "";
    public string RequestHash { get; set; } = "";
}
