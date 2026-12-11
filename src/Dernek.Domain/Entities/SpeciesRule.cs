namespace Dernek.Domain.Entities;

// Uzman belgesiyle tanımlanan idari kapasite sürümüdür; fiziki işlem kuralları içermez.
public enum CampaignSpeciesKind { SmallLivestock, LargeLivestock }
public enum SpeciesRuleStatus { Draft, Approved, Retired }
public sealed class CampaignSpeciesRule : TenantEntity
{
    public CampaignSpeciesKind Species { get; set; }
    public int Version { get; set; }
    public int CapacityUnitsPerRecord { get; set; }
    public Guid EvidenceId { get; set; }
    public EvidenceDocument Evidence { get; set; } = null!;
    public SpeciesRuleStatus Status { get; set; }
    public Guid CreatedBy { get; set; }
    public Guid? ApprovedBy { get; set; }
    public DateTime? ApprovedAtUtc { get; set; }
    public Guid? ReviewEvidenceId { get; set; }
    public DateTime? RetiredAtUtc { get; set; }
    public Guid? RetiredBy { get; set; }
    public Guid Revision { get; set; } = Guid.NewGuid();
}
