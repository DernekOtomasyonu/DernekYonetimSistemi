namespace Dernek.Domain.Entities;
public sealed class OperationReportExport : TenantEntity
{
    public Guid OwnerId { get; set; }
    public Guid? RegionId { get; set; }
    public Guid? OperationId { get; set; }
    public Guid? SiteId { get; set; }
    public DateTime FromUtc { get; set; }
    public DateTime UntilUtc { get; set; }
    public DateTime ExpiresUtc { get; set; }
    public byte[] Content { get; set; } = [];
}
