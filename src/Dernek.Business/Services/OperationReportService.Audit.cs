using System.Globalization;
using System.Text;
using Dernek.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Dernek.Business.Services;

public sealed record OperationalAuditRow(Guid EventId, Guid EntityId, string Module, string Change, DateTime RecordedUtc);
public sealed record AuditExportInput(Guid CommandId, ReportFilter Filter);

public sealed partial class OperationReportService
{
    private async Task<(Guid Tenant, Guid Actor, Guid? Region)> AuditScopeAsync(CancellationToken ct)
    {
        var id = tenant.TenantId ?? throw new UnauthorizedAccessException();
        var actor = user.UserId ?? throw new UnauthorizedAccessException();
        await PermissionPolicy.EnsureAsync(db, id, actor, PermissionArea.AccessManagement, ct);
        if (!await db.Tenants.AnyAsync(x => x.Id == id && x.Status == Dernek.Common.Enums.TenantStatus.Active, ct))
            throw new UnauthorizedAccessException();
        var region = await db.TenantAccessProfiles.Where(x => x.TenantId == id && x.UserId == actor)
            .Select(x => x.RegistryRegionId).SingleOrDefaultAsync(ct);
        return (id, actor, region);
    }

    public async Task<List<OperationalAuditRow>> AuditAsync(ReportFilter filter, Guid? entityId, int offset, CancellationToken ct = default)
    {
        if (filter.FromUtc.Kind != DateTimeKind.Utc || filter.UntilUtc.Kind != DateTimeKind.Utc || filter.UntilUtc <= filter.FromUtc || offset < 0)
            throw new InvalidOperationException("Geçerli tarih aralığı ve sayfa gereklidir.");
        var (id, _, region) = await AuditScopeAsync(ct);
        var ops = db.CampaignOperations.Where(o => o.TenantId == id && (region == null || o.RegionId == region)
            && (filter.OperationId == null || o.Id == filter.OperationId));
        var tasks = db.Set<OperationFieldTask>().Where(t => t.TenantId == id && ops.Any(o => o.Id == t.OperationId)
            && (filter.SiteId == null || t.SiteId == filter.SiteId));
        var wells = db.Set<WaterProject>().Where(w => w.TenantId == id && ops.Any(o => o.Id == w.OperationId)
            && (filter.SiteId == null || w.SiteId == filter.SiteId));
        var taskEvents = db.Set<OperationTaskEvent>().Where(e => e.TenantId == id && tasks.Any(t => t.Id == e.TaskId))
            .Select(e => new { e.Id, EntityId = e.TaskId, Module = 1, State = (int)e.State, e.CreatedAtUtc });
        var wellEvents = db.Set<WaterProjectDecision>().Where(e => e.TenantId == id && wells.Any(w => w.Id == e.WaterProjectId))
            .Select(e => new { e.Id, EntityId = e.WaterProjectId, Module = 2, State = (int)e.Status, e.CreatedAtUtc });
        var orders = db.CampaignOrders.Where(o => o.TenantId == id && ops.Any(c => c.Id == o.OperationId)
            && (filter.SiteId == null || wells.Any(w => w.Id == o.WaterProjectId)));
        var fullTenant = region == null && filter.OperationId == null && filter.SiteId == null;
        var operationEvents = db.OperationEvents.Where(e => e.TenantId == id && (fullTenant
            || tasks.Any(t => t.Id == e.AggregateId) || orders.Any(o => o.Id == e.AggregateId)
            || filter.SiteId == null && ops.Any(o => o.Id == e.AggregateId)
            || filter.OperationId == null && db.OperationSites.Any(site => site.TenantId == id && site.Id == e.AggregateId
                && (filter.SiteId == null || site.Id == filter.SiteId) && (region == null || site.RegionId == region))))
            .Select(e => new { e.Id, EntityId = e.AggregateId, Module = 3, State = (int)e.Kind, e.CreatedAtUtc });
        var registry = db.Set<CampaignRegistryChange>().Where(e => e.TenantId == id && (
            db.CampaignAnimals.Any(a => a.TenantId == id && a.Id == e.AggregateId && ops.Any(o => o.Id == a.OperationId)
                && (filter.SiteId == null || a.SiteId == filter.SiteId))
            || db.Set<CampaignAnimalGroup>().Any(g => g.TenantId == id && g.Id == e.AggregateId && ops.Any(o => o.Id == g.OperationId)
                && (filter.SiteId == null || g.SiteId == filter.SiteId))))
            .Select(e => new { e.Id, EntityId = e.AggregateId, Module = 4, State = 0, e.CreatedAtUtc });
        var entries = await taskEvents.Concat(wellEvents).Concat(operationEvents).Concat(registry).Where(e => e.CreatedAtUtc >= filter.FromUtc && e.CreatedAtUtc < filter.UntilUtc
            && (entityId == null || e.EntityId == entityId)).OrderByDescending(e => e.CreatedAtUtc).ThenBy(e => e.Id).Skip(offset).Take(200).ToListAsync(ct);
        return entries.Select(e => new OperationalAuditRow(e.Id, e.EntityId, e.Module switch { 1 => "FieldTask", 2 => "WaterProject", 3 => "OperationEvent", _ => "Registry" },
            e.Module switch { 1 => ((FieldTaskState)e.State).ToString(), 2 => ((WaterProjectStatus)e.State).ToString(),
                3 => ((OperationEventKind)e.State).ToString(), _ => "RegistryChanged" }, e.CreatedAtUtc)).ToList();
    }

    public async Task<Guid> ExportAuditAsync(AuditExportInput input, CancellationToken ct = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead, ct);
        var (id, actor, region) = await AuditScopeAsync(ct);
        var filter = input.Filter;
        if (input.CommandId == Guid.Empty) throw new InvalidOperationException("İşlem referansı gereklidir.");
        var exports = db.Set<OperationReportExport>();
        var prior = await exports.AsNoTracking().SingleOrDefaultAsync(e => e.TenantId == id && e.Id == input.CommandId, ct);
        if (prior != null)
        {
            if (prior.Code.StartsWith("AUD-") && prior.OwnerId == actor && prior.RegionId == region && prior.FromUtc == filter.FromUtc
                && prior.UntilUtc == filter.UntilUtc && prior.OperationId == filter.OperationId && prior.SiteId == filter.SiteId && prior.ExpiresUtc > DateTime.UtcNow)
                return prior.Id;
            throw new InvalidOperationException("Dışa aktarım referansı kullanılmış.");
        }
        var csv = new StringBuilder("event,entity,module,change,utc\r\n");
        for (var offset = 0; ; offset += 200)
        {
            var entries = await AuditAsync(filter, null, offset, ct);
            foreach (var row in entries)
                csv.Append(CultureInfo.InvariantCulture, $"{row.EventId},{row.EntityId},{row.Module},{row.Change},{row.RecordedUtc:O}\r\n");
            if (entries.Count < 200) break;
        }
        exports.Add(new OperationReportExport { Id = input.CommandId, TenantId = id, OwnerId = actor, Code = $"AUD-{input.CommandId:N}",
            RegionId = region, OperationId = filter.OperationId, SiteId = filter.SiteId, FromUtc = filter.FromUtc,
            UntilUtc = filter.UntilUtc, ExpiresUtc = DateTime.UtcNow.AddHours(1), Content = Encoding.UTF8.GetBytes(csv.ToString()) });
        AuditHelper.Append(db, tenant, user, $"Operasyon denetim geçmişi dışa aktarıldı ({input.CommandId})", "Raporlar");
        try { await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); }
        catch { db.ChangeTracker.Clear(); throw; }
        return input.CommandId;
    }

    public async Task<byte[]> DownloadAuditAsync(Guid key, CancellationToken ct)
    {
        var (id, actor, region) = await AuditScopeAsync(ct);
        return await db.Set<OperationReportExport>().Where(x => x.TenantId == id && x.Id == key && x.Code.StartsWith("AUD-")
            && x.OwnerId == actor && x.RegionId == region && x.ExpiresUtc > DateTime.UtcNow)
            .Select(x => x.Content).SingleOrDefaultAsync(ct) ?? throw new KeyNotFoundException();
    }
}
