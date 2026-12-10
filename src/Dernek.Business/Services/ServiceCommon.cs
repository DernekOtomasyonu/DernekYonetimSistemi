using Dernek.Data.Tenancy;
using Dernek.Domain.Entities;
using Microsoft.EntityFrameworkCore;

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
            Code = $"AUD-{DateTime.UtcNow:HHmmss}",
            TenantId = tenant.TenantId,
            Actor = actor ?? user.UserName,
            ActorUserId = user.UserId,
            Action = action,
            ModuleLabel = module,
            CreatedAtUtc = DateTime.UtcNow
        });
    }
}

internal static class CodeHelper
{
    public static async Task<string> NextAsync<T>(DbSet<T> set, string prefix, int offset, CancellationToken ct = default) where T : TenantEntity
        => $"{prefix}-{offset + await set.IgnoreQueryFilters().CountAsync(ct) + 1}";
}
