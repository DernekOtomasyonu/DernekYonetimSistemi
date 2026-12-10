namespace Dernek.Domain.Entities;

public enum GovernanceMeetingKind
{
    /// <summary>Genel kurul.</summary>
    GeneralAssembly,
    /// <summary>Yönetim kurulu.</summary>
    Board
}
public sealed class GovernanceMeeting : TenantEntity
{
    public GovernanceMeetingKind Kind { get; set; }
    public string Title { get; set; } = "";
    public DateTime MeetingDateUtc { get; set; }
    public DateTime InvitationDateUtc { get; set; }
    public string Location { get; set; } = "";
    public string Agenda { get; set; } = "";
    public Guid InvitationEvidenceId { get; set; }
    public int EligibleCount { get; set; }
    public int AttendeeCount { get; set; }
    public int RequiredQuorum { get; set; }
    public string? Chair { get; set; }
    public Guid? AttendanceEvidenceId { get; set; }
    public Guid? MinutesEvidenceId { get; set; }
    public Guid? NoticeEvidenceId { get; set; }
    public DateTime? NoticeDateUtc { get; set; }
    public Guid RecordedByUserId { get; set; }
}
public sealed class GovernanceDecision : TenantEntity
{
    public Guid MeetingId { get; set; }
    public string DecisionNumber { get; set; } = "";
    public string Description { get; set; } = "";
    public int VotesFor { get; set; }
    public int VotesAgainst { get; set; }
    public int Abstained { get; set; }
    public bool Adopted { get; set; }
    public Guid EvidenceDocumentId { get; set; }
    public Guid RecordedByUserId { get; set; }
}
