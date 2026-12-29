using Dernek.Business.Dtos;
using Dernek.Common.Enums;
using Dernek.Common.Logic;
using Dernek.Data.Persistence;
using Dernek.Data.Tenancy;
using Dernek.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Dernek.Business.Services;

public interface IAdminService
{
    Task<PlatformDashboard> GetDashboardAsync(CancellationToken ct = default);
    Task<List<TenantListItem>> ListTenantsAsync(CancellationToken ct = default);
    Task<List<GlobalMovementItem>> ListGlobalMovementsAsync(CancellationToken ct = default);
    Task<List<GlobalDonationItem>> ListGlobalDonationsAsync(CancellationToken ct = default);
    Task<List<GlobalDonorItem>> ListGlobalDonorsAsync(CancellationToken ct = default);
    Task SetTenantStatusAsync(Guid tenantId, TenantStatus status, CancellationToken ct = default);
}

public sealed class AdminService : IAdminService
{
    private readonly DernekDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly ICurrentUserContext _user;
    public AdminService(DernekDbContext db, ITenantContext tenant, ICurrentUserContext user)
    { _db = db; _tenant = tenant; _user = user; }

    private IQueryable<CashflowEntry> MonthlyIncome(DateTime today)
    {
        var start = new DateTime(today.Year, today.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        var end = today.AddDays(1);
        return FinanceService.DocumentedPayments(_db.CashflowEntries.IgnoreQueryFilters().AsNoTracking(),
                _db.EvidenceDocuments.IgnoreQueryFilters())
            .Where(c => c.Direction == FlowDirection.In && c.Date >= start && c.Date < end);
    }

    public async Task<PlatformDashboard> GetDashboardAsync(CancellationToken ct = default)
    {
        var tenants = await ListTenantsAsync(ct);
        var pending = await _db.CashflowEntries.IgnoreQueryFilters().CountAsync(c => c.Status == MovementStatus.Pending, ct);
        return new PlatformDashboard(tenants.Count, tenants.Count(t => t.Tenant.Status == TenantStatus.Active),
            tenants.Sum(t => t.MemberCount), tenants.Sum(t => t.MonthlyVolumeTry),
            tenants.Count == 0 ? 0 : (int)Math.Round(tenants.Average(t => t.DuesCompliancePct)), pending);
    }

    public async Task<List<TenantListItem>> ListTenantsAsync(CancellationToken ct = default)
    {
        await PermissionPolicy.RequirePlatformAsync(_db, _tenant, _user, ct);
        var tenants = await _db.Tenants.AsNoTracking().OrderBy(t => t.City).ThenBy(t => t.Name).ToListAsync(ct);
        var members = await _db.Members.IgnoreQueryFilters().Where(m => m.MembershipStatus == MembershipStatus.Active)
            .GroupBy(m => m.TenantId).Select(g => new { Id = g.Key, Total = g.Count(), Paid = g.Count(m => m.DuesStatus == DuesStatus.Paid) })
            .ToDictionaryAsync(m => m.Id, ct);
        var branches = await _db.Branches.IgnoreQueryFilters().GroupBy(b => b.TenantId)
            .Select(g => new { Id = g.Key, Total = g.Count() }).ToDictionaryAsync(b => b.Id, b => b.Total, ct);
        var income = await MonthlyIncome(DateTime.UtcNow.Date).GroupBy(c => c.TenantId)
            .Select(g => new { Id = g.Key, Total = g.Sum(c => c.ConfirmedAmountTry!.Value) })
            .ToDictionaryAsync(c => c.Id, c => c.Total, ct);
        return tenants.Select(t =>
        {
            var stats = members.GetValueOrDefault(t.Id);
            var pct = stats == null ? 0 : (int)Math.Round(100d * stats.Paid / stats.Total);
            return new TenantListItem(t, stats?.Total ?? 0, branches.GetValueOrDefault(t.Id), income.GetValueOrDefault(t.Id), pct);
        }).ToList();
    }

    public async Task<List<GlobalMovementItem>> ListGlobalMovementsAsync(CancellationToken ct = default)
    {
        var db = _db;
        await PermissionPolicy.RequirePlatformAsync(_db, _tenant, _user, ct);
        var rows = await db.CashflowEntries.IgnoreQueryFilters().AsNoTracking().OrderByDescending(c => c.Date).ThenByDescending(c => c.CreatedAtUtc).ToListAsync(ct);
        var names = await db.Tenants.AsNoTracking().ToDictionaryAsync(t => t.Id, t => t.Name, ct);
        var linked = (await db.Donations.IgnoreQueryFilters().AsNoTracking().ToListAsync(ct)).ToDictionary(d => (d.TenantId, d.Id));
        return rows.Select(r => new GlobalMovementItem(r, names.GetValueOrDefault(r.TenantId, "-"),
            r.DonationId is { } id ? linked.GetValueOrDefault((r.TenantId, id)) : null)).ToList();
    }

    public async Task<List<GlobalDonationItem>> ListGlobalDonationsAsync(CancellationToken ct = default)
    {
        await PermissionPolicy.RequirePlatformAsync(_db, _tenant, _user, ct);
        var names = await _db.Tenants.AsNoTracking().ToDictionaryAsync(t => t.Id, t => t.Name, ct);
        var donations = await _db.Donations.IgnoreQueryFilters().AsNoTracking()
            .OrderByDescending(d => d.Date).ThenByDescending(d => d.CreatedAtUtc).ToListAsync(ct);
        return donations.Select(d => new GlobalDonationItem(d, names.GetValueOrDefault(d.TenantId, "-"))).ToList();
    }

    public async Task<List<GlobalDonorItem>> ListGlobalDonorsAsync(CancellationToken ct = default)
    {
        await PermissionPolicy.RequirePlatformAsync(_db, _tenant, _user, ct);
        var names = await _db.Tenants.AsNoTracking().ToDictionaryAsync(t => t.Id, t => t.Name, ct);
        var donors = await _db.Donors.IgnoreQueryFilters().AsNoTracking().ToListAsync(ct);
        var donations = await _db.Donations.IgnoreQueryFilters().AsNoTracking().ToListAsync(ct);
        var sacrifices = await _db.QurbaniRecords.IgnoreQueryFilters().AsNoTracking().ToListAsync(ct);

        // Registered identities use the stable ID, including duplicate names. Only unambiguous legacy name matches are grouped.
        var donorById = donors.ToDictionary(d => (d.TenantId, d.Id));
        var donorByName = donors.ToLookup(d => (d.TenantId, d.Name));
        Donor? Resolve(Guid tenantId, Guid? donorId, string name)
        {
            if (donorId.HasValue) return donorById.GetValueOrDefault((tenantId, donorId.Value));
            var matches = donorByName[(tenantId, name)].ToList();
            return matches.Count == 1 ? matches[0] : null;
        }
        var donationGroups = donations.GroupBy(d =>
        {
            var donor = Resolve(d.TenantId, d.DonorId, d.DonorName);
            return (d.TenantId, DonorId: donor?.Id, Name: donor?.Name ?? d.DonorName);
        }).ToDictionary(g => g.Key, g => g.OrderByDescending(d => d.Date).ThenByDescending(d => d.CreatedAtUtc).ToList());
        var sacrificeDonorIds = donations.Where(d => d.QurbaniRecordId.HasValue && d.DonorId.HasValue)
            .GroupBy(d => (d.TenantId, d.QurbaniRecordId!.Value)).ToDictionary(g => g.Key, g => g.First().DonorId);
        var sacrificeGroups = sacrifices.GroupBy(q =>
        {
            var donor = Resolve(q.TenantId, sacrificeDonorIds.GetValueOrDefault((q.TenantId, q.Id)), q.DonorName);
            return (q.TenantId, DonorId: donor?.Id, Name: donor?.Name ?? q.DonorName);
        }).ToDictionary(g => g.Key, g => g.OrderByDescending(q => q.SlaughterDate).ToList());
        var keys = donors.Select(d => (d.TenantId, DonorId: (Guid?)d.Id, d.Name)).Union(donationGroups.Keys).Union(sacrificeGroups.Keys);
        return keys.Select(key =>
        {
            var records = donationGroups.GetValueOrDefault(key) ?? [];
            return new GlobalDonorItem(key.TenantId, names.GetValueOrDefault(key.TenantId, "-"), key.Name,
                key.DonorId is { } id ? donorById.GetValueOrDefault((key.TenantId, id)) : null, records,
                sacrificeGroups.GetValueOrDefault(key) ?? [], records.Where(d => d.Status == DonationStatus.Approved).Sum(d => d.ConfirmedAmountTry ?? ErpLogic.ConvertCurrency(d.Amount, d.Currency, CurrencyCode.TRY)));
        }).OrderBy(d => d.Name).ThenBy(d => d.TenantName).ToList();
    }

    public Task SetTenantStatusAsync(Guid tenantId, TenantStatus status, CancellationToken ct = default) =>
        CommandTransaction.RunAsync(_db, tenantId, async () =>
        {
            await PermissionPolicy.RequirePlatformAsync(_db, _tenant, _user, ct);
            if (!Enum.IsDefined(status)) throw new InvalidOperationException("Dernek durumu geçersiz.");
            var targets = _db.Tenants.Where(t => t.Id == tenantId);
            var code = await targets.Select(t => t.Code).SingleOrDefaultAsync(ct)
                ?? throw new InvalidOperationException("Dernek bulunamadı.");
            if (await targets.Where(t => t.Status != status).ExecuteUpdateAsync(s => s.SetProperty(t => t.Status, status)
                .SetProperty(t => t.UpdatedAtUtc, DateTime.UtcNow), ct) == 1)
            {
                AuditHelper.Append(_db, _tenant, _user, $"{code} dernek durumu {status} olarak güncellendi", "Platform Admin");
                await _db.SaveChangesAsync(ct);
            }
            return tenantId;
        }, ct);
}

public interface IAutomationService
{
    Task<List<AutomationRule>> ListAsync(CancellationToken ct = default);
    Task ToggleAsync(Guid id, CancellationToken ct = default);
    Task RunAsync(Guid id, CancellationToken ct = default);
    Task<List<AuditLogEntry>> RecentAuditAsync(int take = 20, CancellationToken ct = default);
}

public sealed class AutomationService : IAutomationService
{
    private readonly DernekDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly ICurrentUserContext _user;
    public AutomationService(DernekDbContext db, ITenantContext tenant, ICurrentUserContext user)
    { _db = db; _tenant = tenant; _user = user; }

    public async Task<List<AutomationRule>> ListAsync(CancellationToken ct = default)
    {
        await PermissionPolicy.RequirePlatformAsync(_db, _tenant, _user, ct);
        var db = _db;
        return await db.AutomationRules.AsNoTracking().OrderBy(a => a.Code).ToListAsync(ct);
    }

    public async Task ToggleAsync(Guid id, CancellationToken ct = default)
    {
        await PermissionPolicy.RequirePlatformAsync(_db, _tenant, _user, ct);
        var db = _db;
        var rule = await db.AutomationRules.FirstOrDefaultAsync(a => a.Id == id, ct);
        if (rule is null) return;
        rule.Enabled = !rule.Enabled;
        AuditHelper.Append(db, _tenant, _user, $"{rule.Title} {(rule.Enabled ? "etkinleştirildi" : "duraklatıldı")}", "Otomasyon Motoru");
        await db.SaveChangesAsync(ct);
    }

    public async Task RunAsync(Guid id, CancellationToken ct = default)
    {
        await PermissionPolicy.RequirePlatformAsync(_db, _tenant, _user, ct);
        var db = _db;
        var rule = await db.AutomationRules.FirstOrDefaultAsync(a => a.Id == id, ct);
        if (rule is null || !rule.Enabled) return;
        rule.LastRun = "Az önce";
        rule.ExecutionsCount++;

        if (rule.Code == "auto-stock" && _tenant.TenantId.HasValue)
        {
            var critical = await db.InKindInventory.FirstOrDefaultAsync(i => i.Status == InventoryStatus.CriticalStock, ct);
            var title = critical is not null ? $"Kritik stok tedarik emri: {critical.ItemName}" : "Depo stok güvenlik eşiği kontrolü tamamlandı";
            db.ProductivityTasks.Add(new ProductivityTask { TenantId = _tenant.TenantId.Value, Code = CodeHelper.New("VR"), Title = title, Workflow = "Satın Alma & Lojistik", Assignee = "Otomasyon Motoru", DueDate = DateTime.UtcNow, Priority = TaskPriority.High, Completed = false });
        }
        AuditHelper.Append(db, _tenant, _user, $"{rule.Title} manuel çalıştırıldı", "Otomasyon Motoru", "Otomasyon Motoru");
        await db.SaveChangesAsync(ct);
    }

    public async Task<List<AuditLogEntry>> RecentAuditAsync(int take = 20, CancellationToken ct = default)
    {
        await PermissionPolicy.RequirePlatformAsync(_db, _tenant, _user, ct);
        var db = _db;
        return await db.AuditLogs.AsNoTracking().OrderByDescending(a => a.CreatedAtUtc).Take(take).ToListAsync(ct);
    }
}
