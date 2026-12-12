using Dernek.Common.Enums;

namespace Dernek.Domain.Entities;

public class ProjectEvent : TenantEntity
{
    public string Title { get; set; } = "";
    public ProjectKind Kind { get; set; } = ProjectKind.Project;
    public string Branch { get; set; } = "";
    public string? Country { get; set; }
    public string? Region { get; set; }
    public string Lead { get; set; } = "";
    public decimal BudgetTry { get; set; }
    public decimal SpentTry { get; set; }
    public FundingModel? FundingModel { get; set; }
    public string? FixedPackageLabel { get; set; }
    public decimal? FixedPackageTry { get; set; }
    public decimal? FixedRaisedTry { get; set; }
    public decimal? FlexibleRaisedTry { get; set; }
    public int? Supporters { get; set; }
    public int ProgressPct { get; set; }
    public string DateRange { get; set; } = "";
    public int Participants { get; set; }
    public int Capacity { get; set; }
    public ProjectStatus Status { get; set; } = ProjectStatus.Planned;
}

public sealed class ProjectAttendance : TenantEntity
{
    public Guid ProjectId { get; set; }
    public Guid MemberId { get; set; }
}

public class Campaign : TenantEntity
{
    public bool? RequiresCollectionPermit { get; set; }
    public string? PermitNumber { get; set; }
    public DateTime? PermitStartUtc { get; set; }
    public DateTime? PermitEndUtc { get; set; }
    public Guid? PermitEvidenceId { get; set; }
    public Guid? CloseoutEvidenceId { get; set; }
    public DateTime? ClosedAtUtc { get; set; }
    public string Title { get; set; } = "";
    public string Category { get; set; } = "";
    public string? Country { get; set; }
    public string? Region { get; set; }
    public FundingModel? FundingModel { get; set; }
    public string? FixedPackageLabel { get; set; }
    public decimal? FixedPackageTry { get; set; }
    public decimal? FixedRaisedTry { get; set; }
    public decimal? FlexibleRaisedTry { get; set; }
    public decimal TargetTry { get; set; }
    public decimal RaisedTry { get; set; }
    public int Supporters { get; set; }
    public int DaysLeft { get; set; }
    public bool IsFeatured { get; set; }
    public CampaignStatus Status { get; set; } = CampaignStatus.Live;
}
