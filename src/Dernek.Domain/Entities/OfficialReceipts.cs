using Dernek.Common.Enums;

namespace Dernek.Domain.Entities;

public sealed class CollectionAuthority : TenantEntity
{
    public Guid CollectorUserId { get; set; }
    public string CollectorName { get; set; } = "";
    public string BoardDecisionNumber { get; set; } = "";
    public DateTime StartDateUtc { get; set; }
    public DateTime EndDateUtc { get; set; }
    public Guid EvidenceDocumentId { get; set; }
    public Guid GrantedByUserId { get; set; }
    public DateTime? RevokedAtUtc { get; set; }
}

/// <summary>Harici resmî belgenin kaydıdır; uygulama DERBİS belgesi düzenlemez.</summary>
public sealed class ExternalReceipt : TenantEntity
{
    public Guid AuthorityId { get; set; }
    public Guid EvidenceDocumentId { get; set; }
    public string OfficialNumber { get; set; } = "";
    public DateTime IssueDateUtc { get; set; }
    public string DonorName { get; set; } = "";
    public CurrencyCode Currency { get; set; }
    public decimal Total { get; set; }
    public Guid RecordedByUserId { get; set; }
}
public sealed class ExternalReceiptLine : TenantEntity
{
    public Guid ReceiptId { get; set; }
    public Guid CashflowEntryId { get; set; }
    public string RevenueDescription { get; set; } = "";
    public decimal Amount { get; set; }
}
