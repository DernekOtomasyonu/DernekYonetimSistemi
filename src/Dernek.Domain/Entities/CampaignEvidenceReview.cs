namespace Dernek.Domain.Entities;

// Arşiv belgesinin idari incelemesi; fiziksel uygunluk veya işlem izni değildir.
public enum CampaignEvidenceReviewStatus { Pending, Reviewed, Rejected }
public sealed class CampaignEvidenceReview : TenantEntity
{
    public Guid OperationId { get; set; }
    public Guid EvidenceId { get; set; }
    public Guid? ReviewEvidenceId { get; set; }
    public string Reference { get; set; } = "";
    public CampaignEvidenceReviewStatus Status { get; set; }
    public Guid CreatedBy { get; set; }
    public Guid? ReviewedBy { get; set; }
    public DateTime? ReviewedAtUtc { get; set; }
    public Guid Revision { get; set; } = Guid.NewGuid();
}
