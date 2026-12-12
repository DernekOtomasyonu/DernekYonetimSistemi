using System.Globalization;
using Dernek.Common.Enums;
using Dernek.Common.Logic;
using Dernek.Data.Persistence;
using Dernek.Data.Tenancy;
using Dernek.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Dernek.Business.Services;

public sealed class BankDirectoryService(DbContextOptions<DernekDbContext> options, ITenantContext tenant, ICurrentUserContext user)
{
    private async Task RequireAdmin(DernekDbContext db, CancellationToken ct)
    {
        if (user.UserId is not { } actor || !await db.Users.IgnoreQueryFilters().AnyAsync(u =>
            u.Id == actor && u.IsActive && u.Role == UserRole.PlatformAdmin && u.TenantId == null, ct))
            throw new UnauthorizedAccessException("Platform yöneticisi yetkisi gereklidir.");
    }

    public async Task<List<BankDefinition>> ListAsync(bool includeInactive = false, CancellationToken ct = default)
    {
        await using var db = new DernekDbContext(options, tenant);
        if (includeInactive) await RequireAdmin(db, ct);
        return await db.Banks.AsNoTracking().Where(b => includeInactive || b.Active).OrderBy(b => b.Name).ToListAsync(ct);
    }

    public async Task SaveAsync(Guid? id, Guid? revision, BankDefinition input, CancellationToken ct = default)
    {
        await using var db = new DernekDbContext(options, tenant);
        await RequireAdmin(db, ct);
        var name = string.Join(" ", input.Name.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).Normalize();
        if (name.Length is < 1 or > 150) throw new InvalidOperationException("Banka adı 1–150 karakter olmalıdır.");
        var country = input.CountryCode?.Trim().ToUpperInvariant();
        if (country == null || !CountryDirectory.Codes.Contains(country)) throw new InvalidOperationException("Geçerli bir ülke seçiniz.");
        var key = country == "TR" ? name.ToUpper(CultureInfo.GetCultureInfo("tr-TR")) : name.ToUpperInvariant();
        if (await db.Banks.AnyAsync(b => b.CountryCode == country && b.NameKey == key && b.Id != id, ct)) throw new InvalidOperationException("Bu banka zaten tanımlı.");
        var bank = id == null ? new BankDefinition() : await db.Banks.SingleAsync(b => b.Id == id, ct);
        if (id != null && bank.Revision != revision) throw new InvalidOperationException("Tanım başka bir oturumda değişti. Listeyi yenileyin.");
        if (bank.CountryCode != null && bank.CountryCode != country &&
            (bank.SourceUrl != null || await db.FinanceAccounts.IgnoreQueryFilters().AnyAsync(a => a.BankId == bank.Id, ct)))
            throw new InvalidOperationException("Resmî sicilden gelen veya finans hesabına bağlı bankanın ülkesi değiştirilemez.");
        var website = Optional(input.Website, 1024);
        if (website != null && (!Uri.TryCreate(website, UriKind.Absolute, out var url) || url.Scheme is not ("http" or "https") || url.UserInfo.Length != 0))
            throw new InvalidOperationException("Geçerli bir web sitesi adresi giriniz.");
        bank.CountryCode = country;
        bank.Category = Optional(input.Category, 150);
        bank.ClearingCode = Optional(input.ClearingCode, 64);
        bank.Website = website;
        bank.Phone = Optional(input.Phone, 100);
        bank.Fax = Optional(input.Fax, 100);
        bank.Address = Optional(input.Address, 1000);
        bank.Digital = input.Digital;
        if (id == null) db.Banks.Add(bank);
        bank.Name = name;
        bank.NameKey = key;
        bank.Active = input.Active;
        bank.Revision = Guid.NewGuid();
        AuditHelper.Append(db, tenant, user, $"Banka tanımı {(id == null ? "eklendi" : "güncellendi")} · {bank.Name} · {(bank.Active ? "Aktif" : "Pasif")}", "Banka tanımları");
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException) { throw new InvalidOperationException("Tanım kaydedilemedi. Güncel listeyi kontrol edin."); }
    }

    private static string? Optional(string? raw, int max)
    {
        var value = raw?.Trim();
        if (value?.Length > max) throw new InvalidOperationException($"Alan en fazla {max} karakter olabilir.");
        return string.IsNullOrEmpty(value) ? null : value;
    }

    public async Task LinkLegacyAccountAsync(Guid accountId, Guid bankId, CancellationToken ct = default)
    {
        await using var db = new DernekDbContext(options, tenant);
        var scope = tenant.TenantId ?? throw new UnauthorizedAccessException();
        await PermissionPolicy.EnsureAsync(db, scope, user.UserId ?? throw new UnauthorizedAccessException(), PermissionArea.Finance, ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var updated = await db.FinanceAccounts.Where(a => a.Id == accountId && a.TenantId == scope && a.Kind == FinanceAccountKind.Bank &&
            a.BankId == null && db.Banks.Any(b => b.Id == bankId && b.Active)).ExecuteUpdateAsync(p => p.SetProperty(a => a.BankId, bankId), ct);
        if (updated != 1) throw new InvalidOperationException("Hesap veya banka değişti. Listeyi yenileyin.");
        AuditHelper.Append(db, tenant, user, $"Finans hesabı banka tanımına bağlandı · {accountId} / {bankId}", "Finans");
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }
}
