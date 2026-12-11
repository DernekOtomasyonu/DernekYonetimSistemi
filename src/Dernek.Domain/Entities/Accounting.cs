using Dernek.Common.Enums;

namespace Dernek.Domain.Entities;

public enum PostingPurpose
{
    /// <summary>Kasa hesabı.</summary>
    Cash,
    /// <summary>Banka ve ödeme kuruluşu hesabı.</summary>
    Bank,
    /// <summary>Bağış geliri.</summary>
    DonationIncome,
    /// <summary>Aidat geliri.</summary>
    DuesIncome,
    /// <summary>Diğer gelir.</summary>
    OtherIncome,
    /// <summary>Yardım gideri.</summary>
    AidExpense,
    /// <summary>Diğer gider.</summary>
    OtherExpense,
    /// <summary>Belgeli kur farkı düzeltmesi için onaylı hesap.</summary>
    FxDifference
}
public sealed class PostingAccount : TenantEntity
{
    public PostingPurpose Purpose { get; set; }
    public string AccountCode { get; set; } = "";
    public string AccountName { get; set; } = "";
    public Guid EvidenceDocumentId { get; set; }
    public Guid ApprovedByUserId { get; set; }
}
public sealed class AccountingPeriod : TenantEntity
{
    public int Year { get; set; }
    public DateTime? ClosedAtUtc { get; set; }
    public Guid? ClosedByUserId { get; set; }
    public Guid? ClosingEvidenceId { get; set; }
    public decimal? ClosingDebitTry { get; set; }
    public decimal? ClosingCreditTry { get; set; }
}
public sealed class BankStatement : TenantEntity
{
    public Guid FinanceAccountId { get; set; }
    public Guid EvidenceDocumentId { get; set; }
    public DateTime StartDateUtc { get; set; }
    public DateTime EndDateUtc { get; set; }
    public decimal OpeningBalance { get; set; }
    public decimal ClosingBalance { get; set; }
    public string ImportHash { get; set; } = "";
    public Guid ImportedByUserId { get; set; }
    public DateTime? ReconciledAtUtc { get; set; }
    public Guid? ReconciledByUserId { get; set; }
}
public sealed class BankStatementLine : TenantEntity
{
    public Guid StatementId { get; set; }
    public Guid FinanceAccountId { get; set; }
    public DateTime DateUtc { get; set; }
    public string Reference { get; set; } = "";
    public string Description { get; set; } = "";
    /// <summary>Giriş pozitif, çıkış negatif; hesabın kendi para birimi.</summary>
    public decimal Amount { get; set; }
    public Guid? MatchedCashflowId { get; set; }
    public Guid? MatchedByUserId { get; set; }
}
