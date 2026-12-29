using System.Text.Json;
using Dernek.Common.Enums;
using Dernek.Data.Persistence;
using Dernek.Data.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace Dernek.Business.Services;

public enum PrintDocumentKind { Donation, Receipt, Report }

public sealed record PrintTemplate(string Title = "", string Footer = "", bool ShowContact = true, string Accent = "blue");

public sealed record PrintOrganization(string Name, string Address, string Email, string Phone, string Registration);

public sealed record PrintProfile(PrintOrganization Organization, PrintTemplate Template, string? Version);

public sealed class DocumentPrintService(DernekDbContext db, ITenantContext tenant, ICurrentUserContext user)
{
    private Guid TenantId => tenant.TenantId ?? throw new UnauthorizedAccessException();

    private static Dictionary<PrintDocumentKind, PrintTemplate> Templates(string? value) =>
        value is null ? [] : JsonSerializer.Deserialize<Dictionary<PrintDocumentKind, PrintTemplate>>(value) ?? [];

    public async Task<PrintProfile> ReadAsync(PrintDocumentKind kind, CancellationToken ct = default)
    {
        var actor = user.UserId ?? throw new UnauthorizedAccessException();
        if (tenant.TenantId is not { } id)
        {
            if (!await db.Users.AsNoTracking().AnyAsync(u => u.Id == actor && u.IsActive && u.Role == UserRole.PlatformAdmin, ct))
                throw new UnauthorizedAccessException();
            return new(new("DernekOtomasyonu", "", "", "", ""), new(), null);
        }
        if (!await db.Users.AsNoTracking().AnyAsync(u => u.Id == actor && u.IsActive &&
            (u.Role == UserRole.PlatformAdmin || u.TenantId == id), ct))
            throw new UnauthorizedAccessException();

        var row = await db.Tenants.AsNoTracking().Where(t => t.Id == id).Select(t => new
        {
            t.Name, t.LegalTitle, t.Address, t.District, t.City, t.PostalCode, t.Country, t.ContactEmail,
            t.ContactPhone, t.DerbisCode, t.DocumentPrintTemplates
        }).SingleAsync(ct);
        var address = string.Join(" · ", new[] { row.Address, row.District, row.City, row.PostalCode, row.Country }
            .Where(value => !string.IsNullOrWhiteSpace(value)));
        return new(new(string.IsNullOrWhiteSpace(row.LegalTitle) ? row.Name : row.LegalTitle, address,
                row.ContactEmail, row.ContactPhone, row.DerbisCode),
            Templates(row.DocumentPrintTemplates).GetValueOrDefault(kind) ?? new(), row.DocumentPrintTemplates);
    }

    public async Task SaveAsync(PrintDocumentKind kind, PrintTemplate template, string? version, CancellationToken ct = default)
    {
        var id = TenantId;
        var actor = user.UserId ?? throw new UnauthorizedAccessException();
        if (!await db.Users.AsNoTracking().AnyAsync(u => u.Id == actor && u.IsActive &&
            (u.Role == UserRole.PlatformAdmin || (u.Role == UserRole.TenantAdmin && u.TenantId == id)), ct))
            throw new UnauthorizedAccessException();
        if (!Enum.IsDefined(kind) || template.Title.Length > 160 || template.Footer.Length > 300 ||
            template.Accent is not ("blue" or "slate" or "teal"))
            throw new InvalidOperationException("Şablon başlığını, renk seçimini ve alt bilgi uzunluğunu kontrol edin.");

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var current = await db.Tenants.AsNoTracking().Where(t => t.Id == id).Select(t => t.DocumentPrintTemplates).SingleAsync(ct);
        if (current != version) throw new InvalidOperationException("Şablon değişti. Sayfayı yenileyin.");
        var templates = Templates(current);
        templates[kind] = template with { Title = template.Title.Trim(), Footer = template.Footer.Trim() };
        var payload = JsonSerializer.Serialize(templates);
        if (await db.Tenants.Where(t => t.Id == id && t.DocumentPrintTemplates == current)
            .ExecuteUpdateAsync(update => update.SetProperty(t => t.DocumentPrintTemplates, payload), ct) != 1)
            throw new InvalidOperationException("Şablon değişti. Sayfayı yenileyin.");
        AuditHelper.Append(db, tenant, user, $"{kind} çıktı şablonu güncellendi", "Ayarlar");
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
    }
}
