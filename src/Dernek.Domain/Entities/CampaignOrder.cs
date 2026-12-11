using Dernek.Common.Enums;

namespace Dernek.Domain.Entities;

public enum CampaignOrderStatus { Open, Settled, Cancelled }
public enum ShareFundingIssue { ReservationExpired, RuleUnavailable, RefundedCapacityReleased }
public enum OrderRefundStatus { Pending, Confirmed, Cancelled }

// Sipariş bir finans sicili değildir; ürün/fiyat snapshot'ı ve ERP hareket bağlantılarıdır.
public sealed class CampaignOrder : TenantEntity
{
    public Guid? WaterProjectId { get; set; }
    public Guid OperationId { get; set; }
    public CampaignOperation Operation { get; set; } = null!;
    public Guid DonorId { get; set; }
    public Donor Donor { get; set; } = null!;
    public CurrencyCode Currency { get; set; }
    public decimal TotalAmount { get; set; }
    public CampaignOrderStatus Status { get; set; }
    public ShareFundingIssue? FundingIssue { get; set; }
    public Guid CreatedBy { get; set; }
    public string CreationHash { get; set; } = "";
    public Guid Revision { get; set; } = Guid.NewGuid();
    public DateTime? CancelledAtUtc { get; set; }
    public string? CancellationReason { get; set; }
}
public sealed class CampaignOrderLine : TenantEntity
{
    public Guid OrderId { get; set; }
    public CampaignOrder Order { get; set; } = null!;
    public Guid OperationId { get; set; }
    public Guid ProductId { get; set; }
    public CampaignProduct Product { get; set; } = null!;
    public Guid PriceId { get; set; }
    public CampaignPrice Price { get; set; } = null!;
    public string ProductTitle { get; set; } = "";
    public CampaignProductKind ProductKind { get; set; }
    public Guid? SpeciesRuleId { get; set; }
    public CampaignSpeciesRule? SpeciesRule { get; set; }
    public int? RuleCapacitySnapshot { get; set; }
    public int Quantity { get; set; }
    public decimal UnitAmount { get; set; }
    public decimal LineTotal { get; set; }
}
public sealed class CampaignOrderPayment : TenantEntity
{
    public Guid OrderId { get; set; }
    public CampaignOrder Order { get; set; } = null!;
    public Guid DonationId { get; set; }
    public Donation Donation { get; set; } = null!;
    public Guid CreatedBy { get; set; }
}
public sealed class CampaignOrderRefund : TenantEntity
{
    public Guid PaymentId { get; set; }
    public CampaignOrderPayment Payment { get; set; } = null!;
    public Guid CashflowEntryId { get; set; }
    public CashflowEntry CashflowEntry { get; set; } = null!;
    public string Reason { get; set; } = "";
    public Guid RequestedBy { get; set; }
    public OrderRefundStatus Status { get; set; }
    // İlk gelirin geri çevrilen kayıtlı TL değeri; gerçekleşen nakit karşılığı CashflowEntry üzerindedir.
    public decimal? ReversedOriginalTry { get; set; }
    public DateTime? CancelledAtUtc { get; set; }
    public Guid? CancelledBy { get; set; }
    public string? CancellationReason { get; set; }
    public Guid Revision { get; set; } = Guid.NewGuid();
}
