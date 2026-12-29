using Dernek.Common.Enums;
using Dernek.Data.Persistence;
using Dernek.Data.Tenancy;
using Dernek.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Dernek.Business.Services;

public sealed record ReceivingBank(Guid Id, string Bank, string Iban, CurrencyCode Currency, bool Published);
public sealed record DonationFormInfo(string Name, string Slug, decimal[] Presets, ReceivingBank[] Banks);

public sealed class DonationFormService(DbContextOptions<DernekDbContext> options, ITenantContext tenant, ICurrentUserContext user)
{
    private Guid TenantId => tenant.TenantId ?? throw new UnauthorizedAccessException();

    private static string Normalize(string? iban) => string.Concat((iban ?? "").Where(c => !char.IsWhiteSpace(c))).ToUpperInvariant();

    public static bool IsValidIban(string? value) => ValidIban(Normalize(value));

    private static bool ValidIban(string iban)
    {
        if (iban.Length is < 15 or > 34 || !iban.Take(2).All(char.IsAsciiLetterUpper) ||
            !iban.Skip(2).Take(2).All(char.IsAsciiDigit) || !iban.All(char.IsAsciiLetterOrDigit)) return false;
        var remainder = 0;
        foreach (var c in iban[4..] + iban[..4])
            remainder = char.IsAsciiDigit(c) ? (remainder * 10 + c - '0') % 97 : (remainder * 100 + c - 'A' + 10) % 97;
        return remainder == 1;
    }

    public async Task<DonationFormInfo?> ReadAsync(string? publicSlug = null, bool manage = false, CancellationToken ct = default)
    {
        await using var db = new DernekDbContext(options, tenant);
        var tenants = db.Tenants.AsNoTracking().Where(t => t.Status == TenantStatus.Active);
        if (publicSlug is null)
        {
            var id = TenantId;
            tenants = tenants.Where(t => t.Id == id);
            if (manage) await Authorize(db, ct);
        }
        else
        {
            if (manage) throw new UnauthorizedAccessException();
            tenants = tenants.Where(t => t.Slug == publicSlug);
        }
        var org = await tenants.Select(t => new { t.Id, t.Name, t.LegalTitle, t.Slug, t.DonationAmountPresets }).SingleOrDefaultAsync(ct);
        if (org == null) return null;
        var data = await db.FinanceAccounts.IgnoreQueryFilters().AsNoTracking().Where(a => a.TenantId == org.Id && a.Active &&
            a.Kind == FinanceAccountKind.Bank && a.Bank != null && a.Bank.Active && (manage || a.AcceptsDonations)).OrderBy(a => a.Name)
            .Select(a => new { a.Id, BankName = a.Bank!.Name, a.AccountIdentifier, a.Currency, a.AcceptsDonations }).ToArrayAsync(ct);
        var banks = data.Select(a => new ReceivingBank(a.Id, a.BankName, Normalize(a.AccountIdentifier), a.Currency, a.AcceptsDonations))
            .Where(b => ValidIban(b.Iban)).ToArray();
        if (publicSlug != null && banks.Length == 0) return null;
        return new(string.IsNullOrWhiteSpace(org.LegalTitle) ? org.Name : org.LegalTitle, org.Slug,
            DonationPresets.Parse(org.DonationAmountPresets), banks);
    }

    private Task Authorize(DernekDbContext db, CancellationToken ct) => PermissionPolicy.EnsureAsync(db, TenantId, user.UserId ?? throw new UnauthorizedAccessException(), PermissionArea.Finance, ct);

    public async Task PublishAsync(Guid account, bool publish, CancellationToken ct = default)
    {
        await using var db = new DernekDbContext(options, tenant);
        await Authorize(db, ct);
        var id = TenantId;
        var bank = await db.FinanceAccounts.SingleAsync(a => a.TenantId == id && a.Id == account && a.Active && a.Kind == FinanceAccountKind.Bank && (!publish || a.Bank != null && a.Bank.Active), ct);
        if (publish && !IsValidIban(bank.AccountIdentifier)) throw new InvalidOperationException("Geçerli bir IBAN girin.");
        bank.AcceptsDonations = publish;
        AuditHelper.Append(db, tenant, user, publish ? "Bağış hesabı yayımlandı" : "Bağış hesabı yayından kaldırıldı", "Ayarlar");
        await db.SaveChangesAsync(ct);
    }

    public async Task<List<TransferReference>> RecentAsync(CancellationToken ct = default)
    {
        await using var db = new DernekDbContext(options, tenant);
        await Authorize(db, ct);
        var id = TenantId;
        return await db.TransferReferences.AsNoTracking().Where(x => x.TenantId == id).OrderByDescending(x => x.CreatedAtUtc).Take(30).ToListAsync(ct);
    }
}
