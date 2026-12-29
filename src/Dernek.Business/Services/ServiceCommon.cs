using System.Data;
using System.Data.Common;
using Dernek.Data.Persistence;
using Dernek.Data.Tenancy;
using Microsoft.EntityFrameworkCore;
using Dernek.Domain.Entities;

namespace Dernek.Business.Services;

/// <summary>Circuit/request scope'unda oturum sahibi bilgisi. Layout bir kez doldurur, tum servisler audit icin okur.</summary>
public interface ICurrentUserContext
{
    string UserName { get; }
    string? Email { get; }
    Guid? UserId { get; }
    void Set(string userName, string? email, Guid? userId);
}

public sealed class CurrentUserContext : ICurrentUserContext
{
    public string UserName { get; private set; } = "Sistem";
    public string? Email { get; private set; }
    public Guid? UserId { get; private set; }
    public void Set(string userName, string? email, Guid? userId) { UserName = userName; Email = email; UserId = userId; }
}

internal static class AuditHelper
{
    public static void Append(Dernek.Data.Persistence.DernekDbContext db, ITenantContext tenant, ICurrentUserContext user, string action, string module, string? actor = null)
    {
        db.AuditLogs.Add(new AuditLogEntry
        {
            Code = CodeHelper.New("AUD"),
            TenantId = tenant.TenantId,
            Actor = actor ?? user.UserName,
            ActorUserId = user.UserId,
            Action = action,
            ModuleLabel = module,
            CreatedAtUtc = DateTime.UtcNow
        });
    }
}

// Yalnız kimliği ve içeriği tekrar doğrulanan, tüm etkileri veritabanında kalan komutlar içindir.
internal static class CommandTransaction
{
    public static async Task<T> RunAsync<T>(DernekDbContext db, Guid? command, Func<Task<T>> execute, CancellationToken ct)
    {
        for (var attempt = 0; ; attempt++)
        {
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
            try
            {
                var id = await execute();
                await tx.CommitAsync(ct);
                return id;
            }
            catch (Exception ex)
            {
                db.ChangeTracker.Clear();
                // Yarışı kazanan işlemi ancak yeni bir transaction içinde görebiliriz.
                var retryable = ex is DbUpdateConcurrencyException ||
                    ex.GetBaseException() is DbException { SqlState: "40001" or "40P01" or "23505" };
                if (!retryable || command is null || ct.IsCancellationRequested) throw;
                if (attempt >= 2)
                    throw new InvalidOperationException("Kayıt aynı anda değişti. Listeyi yenileyip işlem durumunu kontrol edin.", ex);
            }
        }
    }
}

internal static class FinancialState
{
    // Portalın uzun yaşayan DbContext'inde önceki ekrandan kalan tutar ve durumlarla teyit yapılmaz.
    internal static void RefreshFinancialState(this DernekDbContext db)
    {
        if (db.ChangeTracker.HasChanges())
            throw new InvalidOperationException("Mali işlemden önce kaydedilmemiş değişiklikleri tamamlayın.");
        db.ChangeTracker.Clear();
    }
}

internal static class CodeHelper
{
    // İşlem kodu resmî makbuz numarası değildir. Kayıt sayımı eşzamanlı yazımlarda aynı kodu üretir.
    public static string New(string prefix) => $"{prefix}-{Guid.NewGuid():N}".ToUpperInvariant();
}
