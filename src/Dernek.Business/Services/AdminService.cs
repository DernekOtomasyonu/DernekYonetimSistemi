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
    Task ApproveMovementAsync(Guid cashflowId, CancellationToken ct = default);
    Task ToggleTenantStatusAsync(Guid tenantId, CancellationToken ct = default);
}

public sealed class AdminService : IAdminService
{
    private readonly DernekDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly ICurrentUserContext _user;
    public AdminService(DernekDbContext db, ITenantContext tenant, ICurrentUserContext user)
    { _db = db; _tenant = tenant; _user = user; }

    public async Task<PlatformDashboard> GetDashboardAsync(CancellationToken ct = default)
    {
        var db = _db;
        var tenants = await db.Tenants.AsNoTracking().ToListAsync(ct);
        var memberCount = await db.Members.IgnoreQueryFilters().CountAsync(m => m.MembershipStatus == MembershipStatus.Active, ct);
        var cashIn = await db.CashflowEntries.IgnoreQueryFilters().Where(c => c.Direction == FlowDirection.In && c.Status == MovementStatus.Approved)
            .SumAsync(c => c.Currency == CurrencyCode.TRY ? c.Amount : c.Amount / (c.Currency == CurrencyCode.USD ? 0.0285m : c.Currency == CurrencyCode.EUR ? 0.0264m : 0.0226m), ct);
        var pending = await db.CashflowEntries.IgnoreQueryFilters().CountAsync(c => c.Status == MovementStatus.Pending, ct);
        var avg = 0;
        if (tenants.Count > 0)
        {
            var pcts = new List<int>();
            foreach (var t in tenants)
            {
                var ms = await db.Members.IgnoreQueryFilters().Where(m => m.TenantId == t.Id && m.MembershipStatus == MembershipStatus.Active).Select(m => m.DuesStatus).ToListAsync(ct);
                pcts.Add(ms.Count == 0 ? 0 : (int)Math.Round((double)ms.Count(s => s == DuesStatus.Paid) / ms.Count * 100));
            }
            avg = (int)Math.Round(pcts.Average());
        }
        return new PlatformDashboard(tenants.Count, tenants.Count(t => t.Status == TenantStatus.Active), memberCount, cashIn, avg, pending);
    }

    public async Task<List<TenantListItem>> ListTenantsAsync(CancellationToken ct = default)
    {
        var db = _db;
        var tenants = await db.Tenants.AsNoTracking().OrderBy(t => t.City).ThenBy(t => t.Name).ToListAsync(ct);
        var result = new List<TenantListItem>();
        foreach (var t in tenants)
        {
            var members = await db.Members.IgnoreQueryFilters().Where(m => m.TenantId == t.Id && m.MembershipStatus == MembershipStatus.Active).Select(m => m.DuesStatus).ToListAsync(ct);
            var branchCount = await db.Branches.IgnoreQueryFilters().CountAsync(b => b.TenantId == t.Id, ct);
            var volume = await db.CashflowEntries.IgnoreQueryFilters().Where(c => c.TenantId == t.Id && c.Direction == FlowDirection.In)
                .SumAsync(c => c.Amount, ct);
            var pct = members.Count == 0 ? 0 : (int)Math.Round((double)members.Count(s => s == DuesStatus.Paid) / members.Count * 100);
            result.Add(new TenantListItem(t, members.Count, branchCount, volume, pct));
        }
        return result;
    }

    public async Task<List<GlobalMovementItem>> ListGlobalMovementsAsync(CancellationToken ct = default)
    {
        var db = _db;
        RequirePlatformAdmin();
        var rows = await db.CashflowEntries.IgnoreQueryFilters().AsNoTracking().OrderByDescending(c => c.Date).ThenByDescending(c => c.CreatedAtUtc).ToListAsync(ct);
        var names = await db.Tenants.AsNoTracking().ToDictionaryAsync(t => t.Id, t => t.Name, ct);
        var linked = (await db.Donations.IgnoreQueryFilters().AsNoTracking().ToListAsync(ct)).ToDictionary(d => (d.TenantId, d.Id));
        return rows.Select(r => new GlobalMovementItem(r, names.GetValueOrDefault(r.TenantId, "-"),
            r.DonationId is { } id ? linked.GetValueOrDefault((r.TenantId, id)) : null)).ToList();
    }

    public async Task<List<GlobalDonationItem>> ListGlobalDonationsAsync(CancellationToken ct = default)
    {
        RequirePlatformAdmin();
        var names = await _db.Tenants.AsNoTracking().ToDictionaryAsync(t => t.Id, t => t.Name, ct);
        var donations = await _db.Donations.IgnoreQueryFilters().AsNoTracking()
            .OrderByDescending(d => d.Date).ThenByDescending(d => d.CreatedAtUtc).ToListAsync(ct);
        return donations.Select(d => new GlobalDonationItem(d, names.GetValueOrDefault(d.TenantId, "-"))).ToList();
    }

    public async Task<List<GlobalDonorItem>> ListGlobalDonorsAsync(CancellationToken ct = default)
    {
        RequirePlatformAdmin();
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

    private void RequirePlatformAdmin()
    {
        if (!_tenant.IsPlatformAdmin)
            throw new UnauthorizedAccessException("Bu liste yalnızca platform yöneticisine açıktır.");
    }

    public async Task ApproveMovementAsync(Guid cashflowId, CancellationToken ct = default)
    {
        RequirePlatformAdmin();
        await Task.CompletedTask;
        throw new InvalidOperationException("Ödeme belgesi ve finans hesabı ile mutabakat için ilgili derneğin finans ekranını kullanınız.");
    }

    public async Task ToggleTenantStatusAsync(Guid tenantId, CancellationToken ct = default)
    {
        var db = _db;
        var tenant = await db.Tenants.FirstOrDefaultAsync(t => t.Id == tenantId, ct);
        if (tenant is null) return;
        tenant.Status = tenant.Status == TenantStatus.Active ? TenantStatus.UnderReview : TenantStatus.Active;
        AuditHelper.Append(db, _tenant, _user, $"{tenant.Code} dernek durumu güncellendi", "Platform Admin", "Süper Admin");
        await db.SaveChangesAsync(ct);
    }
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
        var db = _db;
        return await db.AutomationRules.AsNoTracking().OrderBy(a => a.Code).ToListAsync(ct);
    }

    public async Task ToggleAsync(Guid id, CancellationToken ct = default)
    {
        var db = _db;
        var rule = await db.AutomationRules.FirstOrDefaultAsync(a => a.Id == id, ct);
        if (rule is null) return;
        rule.Enabled = !rule.Enabled;
        AuditHelper.Append(db, _tenant, _user, $"{rule.Title} {(rule.Enabled ? "etkinleştirildi" : "duraklatıldı")}", "Otomasyon Motoru");
        await db.SaveChangesAsync(ct);
    }

    public async Task RunAsync(Guid id, CancellationToken ct = default)
    {
        var db = _db;
        var rule = await db.AutomationRules.FirstOrDefaultAsync(a => a.Id == id, ct);
        if (rule is null || !rule.Enabled) return;
        rule.LastRun = "Az önce";
        rule.ExecutionsCount++;

        if (rule.Code == "auto-stock" && _tenant.TenantId.HasValue)
        {
            var critical = await db.InKindInventory.FirstOrDefaultAsync(i => i.Status == InventoryStatus.CriticalStock, ct);
            var title = critical is not null ? $"Kritik stok tedarik emri: {critical.ItemName}" : "Depo stok güvenlik eşiği kontrolü tamamlandı";
            db.ProductivityTasks.Add(new ProductivityTask { TenantId = _tenant.TenantId.Value, Code = await CodeHelper.NextAsync(db.ProductivityTasks, "VR", 10, ct), Title = title, Workflow = "Satın Alma & Lojistik", Assignee = "Otomasyon Motoru", DueDate = DateTime.UtcNow, Priority = TaskPriority.High, Completed = false });
        }
        AuditHelper.Append(db, _tenant, _user, $"{rule.Title} manuel çalıştırıldı", "Otomasyon Motoru", "Otomasyon Motoru");
        await db.SaveChangesAsync(ct);
    }

    public async Task<List<AuditLogEntry>> RecentAuditAsync(int take = 20, CancellationToken ct = default)
    {
        var db = _db;
        return await db.AuditLogs.AsNoTracking().OrderByDescending(a => a.CreatedAtUtc).Take(take).ToListAsync(ct);
    }
}
