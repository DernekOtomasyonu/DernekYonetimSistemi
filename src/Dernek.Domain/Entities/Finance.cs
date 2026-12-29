using System.Linq.Expressions;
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
        DonationMovement.Matches(new DonationMovement { Cash = this, Donation = donation });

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

// Finans ekranındaki eşleştirme ve veritabanındaki inceleme sorgusu aynı kurala dayanır.
public sealed class DonationMovement
{
    public required CashflowEntry Cash { get; init; }
    public required Donation Donation { get; init; }
    public FinanceAccountKind? AccountKind { get; init; }

    // Aynı kural tahsilat ekranında, sunucu komutunda ve geçmiş saha kayıtlarının sorgusunda kullanılır.
    public static Expression<Func<DonationMovement, bool>> AccountRule { get; } = x =>
        x.Donation.Channel == DonationChannel.Cash && x.AccountKind == FinanceAccountKind.Cash ||
        (x.Donation.Channel == DonationChannel.BankTransfer || x.Donation.Channel == DonationChannel.StandingOrder) &&
            x.AccountKind == FinanceAccountKind.Bank ||
        (x.Donation.Channel == DonationChannel.OnlinePos || x.Donation.Channel == DonationChannel.MobileApp) &&
            (x.AccountKind == FinanceAccountKind.Bank || x.AccountKind == FinanceAccountKind.PaymentProvider);

    public static readonly Func<DonationMovement, bool> MatchesAccount = AccountRule.Compile();

    public static Expression<Func<DonationMovement, bool>> MatchRule { get; } = x =>
        x.Cash.TenantId == x.Donation.TenantId && x.Cash.DonationId == x.Donation.Id &&
        x.Cash.CashAidId == null &&
        x.Cash.Category == CashflowCategory.DonationIncome && x.Cash.Direction == FlowDirection.In &&
        x.Cash.Amount > 0 && x.Cash.Amount == x.Donation.Amount && x.Cash.Currency == x.Donation.Currency &&
        (x.Cash.MemberId == null || x.Cash.MemberId == x.Donation.MemberId) &&
        ((x.Donation.Status == DonationStatus.PendingReconciliation && x.Cash.Status == MovementStatus.Pending &&
          x.Cash.ConfirmedAtUtc == null && x.Cash.ConfirmedByUserId == null && x.Cash.ConfirmedAmountTry == null &&
          x.Cash.PaymentReference == null && x.Cash.PaymentAccount == null &&
          x.Cash.FinanceAccountId == null && x.Cash.PaymentEvidenceDocumentId == null &&
          x.Donation.ConfirmedAtUtc == null && x.Donation.ConfirmedByUserId == null && x.Donation.ConfirmedAmountTry == null &&
          x.Donation.PaymentReference == null && x.Donation.PaymentAccount == null) ||
         (x.Donation.Status == DonationStatus.Approved && x.Cash.Status == MovementStatus.Approved &&
          x.Cash.ConfirmedAmountTry > 0 && x.Cash.ConfirmedAmountTry == x.Donation.ConfirmedAmountTry &&
          x.Cash.FinanceAccountId.HasValue && x.Cash.PaymentAccount == x.Cash.FinanceAccountId.Value.ToString().ToLower() &&
          x.Cash.PaymentAccount == x.Donation.PaymentAccount && x.Cash.PaymentEvidenceDocumentId != null &&
          !string.IsNullOrWhiteSpace(x.Cash.PaymentReference) && x.Cash.PaymentReference == x.Donation.PaymentReference) ||
         (x.Donation.Status == DonationStatus.Cancelled && x.Cash.Status == MovementStatus.Cancelled));

    internal static readonly Func<DonationMovement, bool> Matches = MatchRule.Compile();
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
