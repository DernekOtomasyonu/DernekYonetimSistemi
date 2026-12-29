using Dernek.Common.Enums;

namespace Dernek.Domain.Entities;

public class CashflowEntry : TenantEntity
{
    public Guid? DonationId { get; set; }
    public Guid? MemberId { get; set; }
    public Guid? ProjectId { get; set; }
    public Guid? CashAidId { get; set; }
    public Guid? EvidenceDocumentId { get; set; }
    public Guid? FinanceAccountId { get; set; }
    public Guid? PaymentEvidenceDocumentId { get; set; }
    public Guid? RecordedByUserId { get; set; }
    public Guid? ConfirmedByUserId { get; set; }
    public DateTime? ConfirmedAtUtc { get; set; }
    public string? PaymentReference { get; set; }
    public string? PaymentAccount { get; set; }
    public decimal? ConfirmedAmountTry { get; set; }
    public DateTime Date { get; set; }
    public string Description { get; set; } = "";
    public CashflowCategory Category { get; set; }
    public FlowDirection Direction { get; set; } = FlowDirection.In;
    public decimal Amount { get; set; }
    public CurrencyCode Currency { get; set; } = CurrencyCode.TRY;
    /// <summary>Amount alan para biriminde; TRY karsiligi raporlarda hesaplanir.</summary>
    public string Branch { get; set; } = "";
    public MovementStatus Status { get; set; } = MovementStatus.Pending;
    public MovementStatus ApprovalStatus => Status;

    public bool MatchesDonation(Donation donation) =>
        TenantId == donation.TenantId && DonationId == donation.Id && Category == CashflowCategory.DonationIncome &&
        Direction == FlowDirection.In && Amount > 0 && Amount == donation.Amount && Currency == donation.Currency &&
        (MemberId == null || MemberId == donation.MemberId) && donation.Status switch
        {
            DonationStatus.PendingReconciliation => Status == MovementStatus.Pending && ConfirmedAtUtc == null &&
                ConfirmedByUserId == null && ConfirmedAmountTry == null && PaymentReference == null && PaymentAccount == null,
            DonationStatus.Approved => Status == MovementStatus.Approved && ConfirmedAmountTry == donation.ConfirmedAmountTry,
            DonationStatus.Cancelled => Status == MovementStatus.Cancelled,
            _ => false
        };

    // İki hareket aynı bağışı işaret ederse birini rastgele seçmeyiz.
    public static Dictionary<Guid, CashflowEntry> DonationIndex(IEnumerable<Donation> donations, IEnumerable<CashflowEntry> entries)
    {
        var byId = entries.Where(c => c.DonationId.HasValue).ToLookup(c => (c.TenantId, Id: c.DonationId!.Value));
        var result = new Dictionary<Guid, CashflowEntry>();
        foreach (var donation in donations)
        {
            var rows = byId[(donation.TenantId, donation.Id)];
            if (rows.Count() == 1 && rows.First().MatchesDonation(donation)) result.Add(donation.Id, rows.First());
        }
        return result;
    }
}

public class Donation : TenantEntity
{
    public Guid? SustainableProgramId { get; set; }
    /// <summary>Bağışçı sicilindeki değişmez kimlik, eski kayıtlarda bilinmeyebilir.</summary>
    public Guid? DonorId { get; set; }
    public string DonorName { get; set; } = "";
    public string? DonorType { get; set; }
    public Guid? ProjectId { get; set; }
    public Guid? CampaignId { get; set; }
    public Guid? QurbaniRecordId { get; set; }
    public Guid? MemberId { get; set; }
    /// <summary>Bağışı sisteme kaydeden oturum kullanıcısı; bağışçıdan farklı olabilir.</summary>
    public Guid? RecordedByUserId { get; set; }
    public string? RecordedByName { get; set; }
    public string Campaign { get; set; } = "";
    public DonationChannel Channel { get; set; } = DonationChannel.OnlinePos;
    public DonationRestriction Restriction { get; set; } = DonationRestriction.Unrestricted;
    public FundingMode? FundingMode { get; set; }
    /// <summary>Bağışın ödeme kanıtıyla doğrulanan kaynak ülkesi; hedef ülke değildir.</summary>
    public string? SourceCountry { get; set; }
    public Guid? ForeignAidNoticeId { get; set; }
    public string? Country { get; set; }
    public string? Region { get; set; }
    public decimal Amount { get; set; }
    public CurrencyCode Currency { get; set; } = CurrencyCode.TRY;
    public DateTime Date { get; set; }
    /// <summary>Yalnızca uygulama içi işlem referansı; resmî alındı değildir.</summary>
    public string ReceiptNo { get; set; } = "";
    public string? PaymentReference { get; set; }
    public string? PaymentAccount { get; set; }
    public decimal? ConfirmedAmountTry { get; set; }
    public DateTime? ConfirmedAtUtc { get; set; }
    public Guid? ConfirmedByUserId { get; set; }
    public string? OfficialReceiptNumber { get; set; }
    public string? OfficialReceiptEvidence { get; set; }
    public DonationStatus Status { get; set; } = DonationStatus.PendingReconciliation;
}

public class LedgerEntry : TenantEntity
{
    public Guid? CashflowEntryId { get; set; }
    public string VoucherNo { get; set; } = "";
    public DateTime Date { get; set; }
    public string AccountCode { get; set; } = "";
    public string AccountName { get; set; } = "";
    public LedgerFundType FundType { get; set; } = LedgerFundType.UnrestrictedFund;
    public decimal DebitTry { get; set; }
    public decimal CreditTry { get; set; }
    public DerbisSyncStatus DerbisSync { get; set; } = DerbisSyncStatus.Ready;
}

public enum FinanceAccountKind
{
    /// <summary>Fiziksel kasa.</summary>
    Cash,
    /// <summary>Banka hesabı.</summary>
    Bank,
    /// <summary>Ödeme kuruluşu hesabı.</summary>
    PaymentProvider
}
public sealed class FinanceAccount : TenantEntity
{
    public Guid? BankId { get; set; }
    public BankDefinition? Bank { get; set; }
    public bool AvailableForPayment => Active && (Kind != FinanceAccountKind.Bank || Bank?.Active == true);
    public string AccountLabel => Bank is null ? Name : $"{Bank.Name} · {Name}";
    public bool AcceptsDonations { get; set; }
    public string Name { get; set; } = "";
    public FinanceAccountKind Kind { get; set; }
    public string? Institution { get; set; }
    public string? AccountIdentifier { get; set; }
    public CurrencyCode Currency { get; set; }
    public bool Active { get; set; } = true;
}

public sealed class TransferReference : TenantEntity
{
    public Guid AccountId { get; set; }
    public decimal Amount { get; set; }
    public CurrencyCode Currency { get; set; }
}
