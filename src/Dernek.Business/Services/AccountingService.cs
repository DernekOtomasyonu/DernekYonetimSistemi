using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Dernek.Common.Enums;
using Dernek.Data.Persistence;
using Dernek.Data.Tenancy;
using Dernek.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Dernek.Business.Services;

public sealed class AccountingService(DernekDbContext db, ITenantContext tenant, ICurrentUserContext user)
{
    private async Task<(Guid Tenant, Guid Actor)> AuthorizeAsync(CancellationToken ct)
    {
        var id = tenant.TenantId ?? throw new InvalidOperationException("Dernek seçilmelidir.");
        var actor = user.UserId ?? throw new UnauthorizedAccessException();
        if (!await db.Users.AnyAsync(x => x.Id == actor && x.IsActive && (x.Role == UserRole.PlatformAdmin || x.Role == UserRole.TenantAdmin && x.TenantId == id), ct))
            throw new UnauthorizedAccessException("Finans yönetim yetkisi gereklidir.");
        await PermissionPolicy.EnsureAsync(db,id,actor,PermissionArea.Accounting,ct);
        return (id, actor);
    }
    private static string Required(string value, int max) => !string.IsNullOrWhiteSpace(value) && value.Trim().Length <= max ? value.Trim() : throw new InvalidOperationException("Zorunlu alanları kontrol ediniz.");
    private async Task RequireEvidenceAsync(Guid tenantId, Guid evidenceId, CancellationToken ct)
    {
        if (!await db.EvidenceDocuments.AnyAsync(x => x.TenantId == tenantId && x.Id == evidenceId, ct)) throw new InvalidOperationException("Dayanak belge arşivde bulunamadı.");
    }
    public async Task<List<PostingAccount>> ListPostingAccountsAsync(CancellationToken ct = default)
    {
        var (id, _) = await AuthorizeAsync(ct);
        return await db.PostingAccounts.AsNoTracking().Where(x => x.TenantId == id).OrderBy(x => x.Purpose).ToListAsync(ct);
    }
    public async Task ConfigurePostingAccountAsync(PostingPurpose purpose, string code, string name, Guid evidenceId, CancellationToken ct = default)
    {
        var (id, actor) = await AuthorizeAsync(ct);
        if (!Enum.IsDefined(purpose)) throw new InvalidOperationException("Hesap kullanım amacı geçersiz.");
        code = Required(code, 50); name = Required(name, 150);
        await RequireEvidenceAsync(id, evidenceId, ct);
        var item = await db.PostingAccounts.SingleOrDefaultAsync(x => x.TenantId == id && x.Purpose == purpose, ct);
        if (item is null) { item = new PostingAccount { TenantId = id, Purpose = purpose, Code = $"PLAN-{Guid.NewGuid():N}" }; db.PostingAccounts.Add(item); }
        item.AccountCode = code; item.AccountName = name; item.EvidenceDocumentId = evidenceId; item.ApprovedByUserId = actor;
        AuditHelper.Append(db, tenant, user, $"{purpose} muhasebe eşlemesi güncellendi", "Muhasebe");
        await db.SaveChangesAsync(ct);
    }
    public async Task<List<AccountingPeriod>> ListPeriodsAsync(CancellationToken ct = default)
    {
        var (id, _) = await AuthorizeAsync(ct);
        return await db.AccountingPeriods.AsNoTracking().Where(x => x.TenantId == id).OrderByDescending(x => x.Year).ToListAsync(ct);
    }
    public async Task OpenPeriodAsync(int year, CancellationToken ct = default)
    {
        var (id, _) = await AuthorizeAsync(ct);
        if (year < 1900 || year > DateTime.UtcNow.Year + 1 || await db.AccountingPeriods.AnyAsync(x => x.TenantId == id && x.Year == year, ct)) throw new InvalidOperationException("Dönem geçersiz veya mevcut.");
        db.AccountingPeriods.Add(new AccountingPeriod { TenantId = id, Year = year, Code = $"PER-{year}" });
        AuditHelper.Append(db, tenant, user, $"{year} muhasebe dönemi açıldı", "Muhasebe");
        await db.SaveChangesAsync(ct);
    }
    internal static async Task EnsureOpenAsync(DernekDbContext db, Guid tenantId, DateTime date, CancellationToken ct)
    {
        if (await db.AccountingPeriods.AnyAsync(x => x.TenantId == tenantId && x.Year == date.Year && x.ClosedAtUtc.HasValue, ct))
            throw new InvalidOperationException("Muhasebe dönemi kapalı. Bu döneme kayıt yapılamaz.");
    }
    public async Task ClosePeriodAsync(int year, Guid evidenceId, CancellationToken ct = default)
    {
        var (id, actor) = await AuthorizeAsync(ct);
        if (year >= DateTime.UtcNow.Year) throw new InvalidOperationException("Henüz bitmemiş mali dönem kapatılamaz.");
        await RequireEvidenceAsync(id, evidenceId, ct);
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        var period = await db.AccountingPeriods.SingleAsync(x => x.TenantId == id && x.Year == year, ct);
        if (period.ClosedAtUtc.HasValue) throw new InvalidOperationException("Dönem zaten kapatılmış.");
        var start = new DateTime(year, 1, 1, 0, 0, 0, DateTimeKind.Utc); var end = start.AddYears(1);
        if (await db.CashflowEntries.AnyAsync(x => x.TenantId == id && x.Date >= start && x.Date < end && x.Status == MovementStatus.Pending, ct)) throw new InvalidOperationException("Bekleyen finansal hareketler tamamlanmadan dönem kapatılamaz.");
        if (await db.BankStatements.AnyAsync(x => x.TenantId == id && x.StartDateUtc < end && x.EndDateUtc >= start && !x.ReconciledAtUtc.HasValue, ct)) throw new InvalidOperationException("Açık banka mutabakatı bulunuyor.");
        var approved = await db.CashflowEntries.AsNoTracking().Where(x => x.TenantId == id && x.Date >= start && x.Date < end && x.Status == MovementStatus.Approved).ToListAsync(ct);
        var ledger = await db.LedgerEntries.AsNoTracking().Where(x => x.TenantId == id && x.Date >= start && x.Date < end && x.CashflowEntryId.HasValue).ToListAsync(ct);
        if (approved.Any(c => !c.ConfirmedAmountTry.HasValue || !c.PaymentEvidenceDocumentId.HasValue || ledger.Where(l => l.CashflowEntryId == c.Id).Sum(l => l.DebitTry) != c.ConfirmedAmountTry || ledger.Where(l => l.CashflowEntryId == c.Id).Sum(l => l.CreditTry) != c.ConfirmedAmountTry))
            throw new InvalidOperationException("Eski veya muhasebe fişi eksik hareketler var; önce mali müşavir incelemesi gerekir.");
        var bankAccountIds = await db.FinanceAccounts.Where(x => x.TenantId == id && x.Kind != FinanceAccountKind.Cash).Select(x => x.Id).ToListAsync(ct);
        var matched = await db.BankStatementLines.Where(x => x.TenantId == id && x.MatchedCashflowId.HasValue).Select(x => x.MatchedCashflowId!.Value).ToListAsync(ct);
        if (approved.Any(c => c.FinanceAccountId.HasValue && bankAccountIds.Contains(c.FinanceAccountId.Value) && !matched.Contains(c.Id)))
            throw new InvalidOperationException("Banka/ödeme kuruluşu hareketleri ekstre ile eşleştirilmelidir.");
        var debit = ledger.Sum(x => x.DebitTry); var credit = ledger.Sum(x => x.CreditTry);
        if (debit != credit) throw new InvalidOperationException("Muhasebe fişleri dengeli değil.");
        period.ClosedAtUtc = DateTime.UtcNow; period.ClosedByUserId = actor; period.ClosingEvidenceId = evidenceId; period.ClosingDebitTry = debit; period.ClosingCreditTry = credit;
        AuditHelper.Append(db, tenant, user, $"{year} muhasebe dönemi kapatıldı", "Muhasebe");
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
    }
    public async Task<List<BankStatement>> ListStatementsAsync(CancellationToken ct = default)
    {
        var (id, _) = await AuthorizeAsync(ct);
        return await db.BankStatements.AsNoTracking().Where(x => x.TenantId == id).OrderByDescending(x => x.EndDateUtc).ToListAsync(ct);
    }
    public async Task<List<BankStatementLine>> ListStatementLinesAsync(Guid statementId, CancellationToken ct = default)
    {
        var (id, _) = await AuthorizeAsync(ct);
        return await db.BankStatementLines.AsNoTracking().Where(x => x.TenantId == id && x.StatementId == statementId).OrderBy(x => x.DateUtc).ThenBy(x => x.Reference).ToListAsync(ct);
    }
    public async Task ImportStatementAsync(Guid accountId, Guid evidenceId, DateTime start, DateTime end, decimal opening, decimal closing, string csv, CancellationToken ct = default)
    {
        var (id, actor) = await AuthorizeAsync(ct);
        await RequireEvidenceAsync(id, evidenceId, ct);
        var account = await db.FinanceAccounts.SingleOrDefaultAsync(x => x.TenantId == id && x.Id == accountId && x.Active && x.Kind != FinanceAccountKind.Cash && (x.Kind != FinanceAccountKind.Bank || x.Bank != null && x.Bank.Active), ct) ?? throw new InvalidOperationException("Aktif banka/ödeme hesabı seçiniz.");
        start = DateTime.SpecifyKind(start.Date, DateTimeKind.Utc); end = DateTime.SpecifyKind(end.Date, DateTimeKind.Utc);
        if (end < start || end > DateTime.UtcNow.Date || start.Year < 1900 || csv.Length > 1_000_000) throw new InvalidOperationException("Ekstre aralığı veya dosya boyutu geçersiz.");
        var rows = ParseStatement(csv);
        if (rows.Count == 0 || rows.Any(x => x.DateUtc < start || x.DateUtc > end) || opening + rows.Sum(x => x.Amount) != closing)
            throw new InvalidOperationException("Ekstre tarihleri veya açılış/kapanış bakiyesi tutarsız.");
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        for (var year = start.Year; year <= end.Year; year++) await EnsureOpenAsync(db, id, new DateTime(year,1,1), ct);
        if (await db.BankStatements.AnyAsync(x => x.TenantId == id && x.FinanceAccountId == account.Id && x.StartDateUtc <= end && x.EndDateUtc >= start, ct))
            throw new InvalidOperationException("Bu hesap için çakışan ekstre var.");
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(csv)));
        var statement = new BankStatement { TenantId = id, FinanceAccountId = account.Id, EvidenceDocumentId = evidenceId, StartDateUtc = start, EndDateUtc = end,
            OpeningBalance = opening, ClosingBalance = closing, ImportHash = hash, ImportedByUserId = actor, Code = $"BNK-{Guid.NewGuid():N}" };
        db.BankStatements.Add(statement);
        foreach (var row in rows) { row.TenantId = id; row.StatementId = statement.Id; row.FinanceAccountId = account.Id; row.Code = $"BNL-{Guid.NewGuid():N}"; db.BankStatementLines.Add(row); }
        AuditHelper.Append(db, tenant, user, $"{statement.Code} ekstre içe aktarıldı", "Banka Mutabakatı");
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
    }
    private static List<BankStatementLine> ParseStatement(string csv)
    {
        // Kontrollü içe aktarma biçimi: tarih;referans;tutar;açıklama. Tutar invariant ondalık nokta.
        var lines = csv.TrimStart('\uFEFF').Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);
        if (lines.Length is < 2 or > 5001 || !lines[0].Trim().Equals("date;reference;amount;description", StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("CSV başlığı date;reference;amount;description olmalıdır.");
        var result = new List<BankStatementLine>(); var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach(var line in lines.Skip(1))
        {
            var fields = line.Split(';', 4);
            if (fields.Length != 4 || !DateTime.TryParseExact(fields[0].Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ||
                !decimal.TryParse(fields[2].Trim(), NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var amount) || amount == 0 || amount > 9999999999999999m || amount < -9999999999999999m || decimal.Round(amount,2) != amount)
                throw new InvalidOperationException("Geçersiz ekstre satırı.");
            var reference = Required(fields[1], 256); if (!seen.Add(reference)) throw new InvalidOperationException("Ekstrede tekrarlanan referans var.");
            result.Add(new BankStatementLine { DateUtc = DateTime.SpecifyKind(date, DateTimeKind.Utc), Reference = reference, Amount = amount, Description = Required(fields[3], 500) });
        }
        return result;
    }
    public async Task MatchAsync(Guid lineId, Guid cashflowId, CancellationToken ct = default)
    {
        var (id, actor) = await AuthorizeAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        var line = await db.BankStatementLines.SingleAsync(x => x.TenantId == id && x.Id == lineId, ct);
        var statement = await db.BankStatements.SingleAsync(x => x.TenantId == id && x.Id == line.StatementId, ct);
        var flow = await db.CashflowEntries.SingleAsync(x => x.TenantId == id && x.Id == cashflowId, ct);
        await EnsureOpenAsync(db, id, flow.Date, ct);
        if (statement.ReconciledAtUtc.HasValue || line.MatchedCashflowId.HasValue || flow.Status != MovementStatus.Approved || flow.FinanceAccountId != line.FinanceAccountId || flow.PaymentReference != line.Reference ||
            (flow.Direction == FlowDirection.In ? flow.Amount : -flow.Amount) != line.Amount || flow.Date.Date != line.DateUtc.Date ||
            await db.BankStatementLines.AnyAsync(x => x.TenantId == id && x.MatchedCashflowId == flow.Id, ct))
            throw new InvalidOperationException("Hesap, tarih, tutar, yön ve referans birebir eşleşmelidir.");
        line.MatchedCashflowId = flow.Id; line.MatchedByUserId = actor;
        AuditHelper.Append(db, tenant, user, $"{line.Code} ekstre satırı eşleştirildi", "Banka Mutabakatı");
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
    }
    public async Task FinalizeStatementAsync(Guid statementId, CancellationToken ct = default)
    {
        var (id, actor) = await AuthorizeAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        var statement = await db.BankStatements.SingleAsync(x => x.TenantId == id && x.Id == statementId, ct);
        if (statement.ReconciledAtUtc.HasValue || statement.ImportedByUserId == actor) throw new InvalidOperationException("Ekstreyi yükleyenden farklı yönetici mutabakatı kapatmalıdır.");
        if (await db.BankStatementLines.AnyAsync(x => x.TenantId == id && x.StatementId == statementId && !x.MatchedCashflowId.HasValue)) throw new InvalidOperationException("Eşleşmeyen ekstre satırları var.");
        var lines = await db.BankStatementLines.Where(x => x.TenantId == id && x.StatementId == statementId).Select(x => x.MatchedCashflowId).ToListAsync(ct);
        if (await db.CashflowEntries.AnyAsync(x => x.TenantId == id && x.FinanceAccountId == statement.FinanceAccountId && x.Status == MovementStatus.Approved && x.Date >= statement.StartDateUtc && x.Date <= statement.EndDateUtc && !lines.Contains(x.Id), ct))
            throw new InvalidOperationException("Ekstre dışında kalan onaylı finansal hareketler var.");
        statement.ReconciledAtUtc = DateTime.UtcNow; statement.ReconciledByUserId = actor;
        AuditHelper.Append(db, tenant, user, $"{statement.Code} mutabakatı kapatıldı", "Banka Mutabakatı");
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
    }
}
