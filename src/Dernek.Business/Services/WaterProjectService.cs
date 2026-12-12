using System.Data;
using Dernek.Common.Enums;
using Dernek.Data.Persistence;
using Dernek.Data.Tenancy;
using Dernek.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Dernek.Business.Services;

public sealed record WaterProjectInput(Guid CommandId, Guid ProjectEventId, Guid OperationId, Guid SiteId, FundingModel Model, CurrencyCode Currency, decimal Target, int? FixedCapacity);
public sealed record WaterDecision(Guid Revision, Guid EvidenceId, WaterProjectStatus Status, string Note);
public sealed record WaterStageInput(Guid CommandId, Guid Revision, string Title, int Weight, DateTime DueUtc, Guid? PrerequisiteId = null);
public sealed record WaterProductInput(Guid Revision, Guid ProductId);
public sealed record WaterContributor(Guid DonorId, string Name, string OrderCode, decimal Amount, CampaignOrderStatus Status, int PublishedMediaCount);
public sealed record WaterFunding(decimal Confirmed, decimal Pending, decimal Refunds, int Donors);
public sealed record WaterProjectView(WaterProject Project, string Title);
public sealed record WaterCatalog(List<FieldOption> Projects, List<FieldOption> Campaigns, List<FieldOption> Sites, List<FieldOption> Products);
public sealed class WaterProjectService(DernekDbContext db, CampaignAnimalService registry, ITenantContext tenant, ICurrentUserContext user)
{
    public async Task<WaterCatalog> CatalogAsync(CancellationToken ct = default)
    {
        var (id, actor) = await registry.ScopeAsync(ct);
        var region = await db.TenantAccessProfiles.Where(x => x.TenantId == id && x.UserId == actor).Select(x => x.RegistryRegionId).SingleOrDefaultAsync(ct);
        var campaigns = db.CampaignOperations.Where(x => x.TenantId == id && x.AidKind == CampaignAidKind.WaterWell && x.Status != CampaignOperationStatus.Closed
            && (region == null || region == x.RegionId));
        return new(await db.ProjectEvents.Where(x => x.TenantId == id && x.Kind == ProjectKind.Project && x.Status != ProjectStatus.Completed)
            .Select(x => new FieldOption(x.Id, x.Title)).ToListAsync(ct),
            await campaigns.Select(x => new FieldOption(x.Id, x.Campaign.Title)).ToListAsync(ct),
            await db.OperationSites.Where(x => x.TenantId == id && x.Active && (region == null || region == x.RegionId)).Select(x => new FieldOption(x.Id, x.Name)).ToListAsync(ct),
            await db.CampaignProducts.Where(x => x.TenantId == id && x.Enabled && campaigns.Any(c => c.Id == x.OperationId)).Select(x => new FieldOption(x.Id, x.Title)).ToListAsync(ct));
    }

    public async Task<List<WaterProjectView>> ListAsync(CancellationToken ct = default)
    {
        var (id, actor) = await registry.ScopeAsync(ct);
        var region = await db.TenantAccessProfiles.Where(x => x.TenantId == id && x.UserId == actor).Select(x => x.RegistryRegionId).SingleOrDefaultAsync(ct);
        return await (from w in db.Set<WaterProject>().AsNoTracking() join p in db.ProjectEvents on new { w.TenantId, Id = w.ProjectEventId } equals new { p.TenantId, p.Id }
            where w.TenantId == id && (region == null || db.OperationSites.Any(s => s.TenantId == id && s.Id == w.SiteId && s.RegionId == region))
            orderby p.Title select new WaterProjectView(w,p.Title)).ToListAsync(ct);
    }

    private async Task<(WaterProject Project, Guid Actor)> FindAsync(Guid key, CancellationToken ct)
    {
        var (id, actor) = await registry.ScopeAsync(ct);
        var row = await db.Set<WaterProject>().SingleOrDefaultAsync(x => x.TenantId == id && x.Id == key, ct) ?? throw new KeyNotFoundException();
        await registry.EnsureOperationScopeAsync(id, row.OperationId, ct);
        await db.Entry(row).ReloadAsync(ct);
        return (row, actor);
    }

    public async Task<Guid> CreateAsync(WaterProjectInput input, CancellationToken ct = default)
    {
        var (id, actor) = await registry.ScopeAsync(ct);
        await registry.EnsureOperationScopeAsync(id, input.OperationId, ct);
        var prior = await db.Set<WaterProject>().AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == id && x.Id == input.CommandId, ct);
        if (prior != null)
        {
            if (prior.CreatedBy == actor && prior.ProjectEventId == input.ProjectEventId && prior.OperationId == input.OperationId && prior.SiteId == input.SiteId
                && prior.Currency == input.Currency && prior.Target == input.Target && prior.FixedCapacity == input.FixedCapacity && prior.Model == input.Model) return prior.Id;
            throw new InvalidOperationException("Komut kullanılmış.");
        }
        if (input.CommandId == Guid.Empty || !Enum.IsDefined(input.Model) || !Enum.IsDefined(input.Currency) || !CampaignOrderService.ValidAmount(input.Target)
            || input.FixedCapacity is <= 0 || !await db.ProjectEvents.AnyAsync(x => x.TenantId == id && x.Id == input.ProjectEventId && x.Kind == ProjectKind.Project && x.Status != ProjectStatus.Completed, ct)
            || !await db.CampaignOperations.AnyAsync(x => x.TenantId == id && x.Id == input.OperationId && x.AidKind == CampaignAidKind.WaterWell
                && x.Status != CampaignOperationStatus.Closed && db.OperationSites.Any(s => s.TenantId == id && s.Id == input.SiteId && s.Active && s.RegionId == x.RegionId), ct))
            throw new InvalidOperationException("Açık proje, su kuyusu kampanyası, uygun saha ve hedef gereklidir.");
        var row = new WaterProject { Id = input.CommandId, TenantId = id, Code = $"W-{input.CommandId:N}", ProjectEventId = input.ProjectEventId,
            OperationId = input.OperationId, SiteId = input.SiteId, Target = input.Target, Currency = input.Currency, Model = input.Model, FixedCapacity = input.FixedCapacity, CreatedBy = actor };
        db.Add(row); await SaveAsync(row, "Su kuyusu proje kaydı oluşturuldu", ct); return row.Id;
    }

    public async Task<List<Guid>> LinkedProductsAsync(Guid key, CancellationToken ct = default)
    {
        var (project, _) = await FindAsync(key, ct);
        return await db.Set<WaterProjectProduct>().AsNoTracking()
            .Where(x => x.TenantId == project.TenantId && x.OperationId == project.OperationId && x.WaterProjectId == key)
            .Select(x => x.ProductId).ToListAsync(ct);
    }

    public async Task LinkProductAsync(Guid key, WaterProductInput input, CancellationToken ct = default)
    {
        var (row, _) = await FindAsync(key, ct);
        var links = db.Set<WaterProjectProduct>();
        if (await links.AnyAsync(x => x.TenantId == row.TenantId && x.ProductId == input.ProductId && x.WaterProjectId == key, ct)) return;
        if (row.Status != WaterProjectStatus.Draft || row.Revision != input.Revision ||
            !await db.CampaignProducts.AnyAsync(x => x.TenantId == row.TenantId && x.OperationId == row.OperationId && x.Id == input.ProductId
                && x.Enabled && (row.Model == FundingModel.Hybrid || (row.Model == FundingModel.Flexible) == (x.Kind == CampaignProductKind.FlexibleContribution)), ct))
            throw new InvalidOperationException("Taslak projeye uyumlu ürün seçiniz.");
        links.Add(new WaterProjectProduct { TenantId = row.TenantId, WaterProjectId = key, OperationId = row.OperationId, ProductId = input.ProductId, Code = $"WP-{Guid.NewGuid():N}" });
        await SaveAsync(row, "Proje ürünü bağlandı", ct);
    }

    public async Task<Guid> StageAsync(Guid key, WaterStageInput input, CancellationToken ct = default)
    {
        var (row, actor) = await FindAsync(key, ct);
        var stages = db.Set<WaterStage>().Where(x => x.TenantId == row.TenantId && x.WaterProjectId == key);
        var title = input.Title?.Trim() ?? "";
        var prior = await stages.AsNoTracking().SingleOrDefaultAsync(x => x.Id == input.CommandId, ct);
        if (prior != null && prior.CreatedBy == actor && prior.Title == title && prior.Weight == input.Weight && prior.PrerequisiteId == input.PrerequisiteId
            && Math.Abs((prior.DueUtc - input.DueUtc).Ticks) < 10) return prior.Id;
        if (input.CommandId == Guid.Empty || row.Status != WaterProjectStatus.Draft || row.Revision != input.Revision || title.Length is < 1 or > 160 ||
            input.Weight is < 1 or > 100 || input.DueUtc.Kind != DateTimeKind.Utc || await stages.SumAsync(x => x.Weight, ct) + input.Weight > 100 ||
            input.PrerequisiteId.HasValue && !await stages.AnyAsync(x => x.Id == input.PrerequisiteId && x.DueUtc <= input.DueUtc, ct))
            throw new InvalidOperationException("Aşama sırası, tarih veya ağırlık geçersiz.");
        db.Add(new WaterStage { Id = input.CommandId, TenantId = row.TenantId, WaterProjectId = key, OperationId = row.OperationId, SiteId = row.SiteId,
            CreatedBy = actor, Title = title, Weight = input.Weight, DueUtc = input.DueUtc, PrerequisiteId = input.PrerequisiteId, Code = $"WS-{input.CommandId:N}" });
        await SaveAsync(row, "Proje aşaması eklendi", ct); return input.CommandId;
    }

    public async Task<List<WaterStage>> StagesAsync(Guid key, CancellationToken ct = default)
    {
        var (row, _) = await FindAsync(key, ct);
        return await db.Set<WaterStage>().AsNoTracking().Where(x => x.TenantId == row.TenantId && x.WaterProjectId == key).OrderBy(x => x.DueUtc).ToListAsync(ct);
    }

    public async Task<List<WaterContributor>> ContributorsAsync(Guid key, CancellationToken ct = default)
    {
        var (project, _) = await FindAsync(key, ct);
        var id = project.TenantId;
        return await db.CampaignOrders.AsNoTracking().Where(o => o.TenantId == id && o.OperationId == project.OperationId &&
            o.WaterProjectId == key && o.Status != CampaignOrderStatus.Cancelled).OrderBy(o => o.Donor.Name).ThenBy(o => o.Code)
            .Select(o => new WaterContributor(o.DonorId, o.Donor.Name, o.Code, o.TotalAmount, o.Status,
                db.Set<FieldMediaWaterOrder>().Count(l => l.TenantId == id && l.OrderId == o.Id &&
                    db.Set<FieldMedia>().Any(v => v.TenantId == id && v.Id == l.MediaId && v.State == FieldMediaState.Published)))).ToListAsync(ct);
    }

    public async Task<WaterFunding> FundingAsync(Guid key, CancellationToken ct = default)
    {
        var (row, _) = await FindAsync(key, ct);
        var pays = db.CampaignOrderPayments.Where(p => p.TenantId == row.TenantId && p.Order.WaterProjectId == key);
        var gross = await pays.Where(p => p.Donation.Status == DonationStatus.Approved).SumAsync(p => p.Donation.Amount, ct);
        var pending = await pays.Where(p => p.Donation.Status == DonationStatus.PendingReconciliation).SumAsync(p => p.Donation.Amount, ct);
        var refunds = await db.CampaignOrderRefunds.Where(r => r.TenantId == row.TenantId && r.Payment.Order.WaterProjectId == key && r.Status == OrderRefundStatus.Confirmed)
            .SumAsync(r => r.CashflowEntry.Amount, ct);
        var donors = await pays.Where(p => p.Donation.Status == DonationStatus.Approved).Select(p => p.Order.DonorId).Distinct().CountAsync(ct);
        return new(gross - refunds, pending, refunds, donors);
    }

    public async Task DecideAsync(Guid key, WaterDecision input, CancellationToken ct = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            var (row, actor) = await FindAsync(key, ct);
            var id = row.TenantId; var note = input.Note?.Trim() ?? "";
            var decisions = db.Set<WaterProjectDecision>();
            if (await decisions.AnyAsync(x => x.TenantId == id && x.WaterProjectId == key && x.Status == input.Status && x.ActorId == actor && x.EvidenceId == input.EvidenceId && x.Note == note, ct)) return;
            if (row.Revision != input.Revision || row.CreatedBy == actor || note.Length is < 1 or > 500 ||
                !await db.EvidenceDocuments.AnyAsync(x => x.TenantId == id && x.Id == input.EvidenceId, ct)) throw new InvalidOperationException("Güncel kayıt, ayrı onaylayan ve belge gereklidir.");
            var stages = db.Set<WaterStage>().Where(x => x.TenantId == id && x.WaterProjectId == key);
            if (input.Status == WaterProjectStatus.Approved && row.Status == WaterProjectStatus.Draft)
            {
                if (await stages.SumAsync(x => x.Weight, ct) != 100 || !await db.Set<WaterProjectProduct>().AnyAsync(x => x.TenantId == id && x.WaterProjectId == key, ct))
                    throw new InvalidOperationException("Ürün bağlantısı ve toplam ağırlığı 100 olan aşamalar gereklidir.");
                foreach (var stage in await stages.ToListAsync(ct))
                    db.Add(new OperationFieldTask { TenantId = id, OperationId = row.OperationId, SiteId = row.SiteId, WaterStageId = stage.Id,
                        Code = $"TASK-{Guid.NewGuid():N}", Title = stage.Title, DueUtc = stage.DueUtc, CreatedBy = actor });
            }
            else if (input.Status == WaterProjectStatus.Delivered && row.Status == WaterProjectStatus.Approved)
            {
                var funding = await FundingAsync(key, ct);
                if (funding.Confirmed < row.Target || funding.Pending != 0 || await stages.AnyAsync(x => x.ApprovedAtUtc == null, ct))
                    throw new InvalidOperationException("Net fonlama ve onaylı aşamalar tamamlanmalıdır.");
            }
            else if (!(input.Status == WaterProjectStatus.Closed && row.Status == WaterProjectStatus.Delivered)) throw new InvalidOperationException("Proje geçişi geçersiz.");
            if (input.Status is WaterProjectStatus.Delivered or WaterProjectStatus.Closed &&
                (await db.CampaignOrders.AnyAsync(x => x.TenantId == id && x.WaterProjectId == key && x.Status == CampaignOrderStatus.Open, ct) ||
                await db.CampaignOrderRefunds.AnyAsync(x => x.TenantId == id && x.Payment.Order.WaterProjectId == key && x.Status == OrderRefundStatus.Pending, ct)))
                throw new InvalidOperationException("Açık sipariş veya bekleyen iade mevcut.");
            row.Status = input.Status;
            decisions.Add(new WaterProjectDecision { TenantId = id, WaterProjectId = key, Status = input.Status, ActorId = actor,
                EvidenceId = input.EvidenceId, Note = note, Code = $"WD-{Guid.NewGuid():N}" });
            await SaveAsync(row, $"Su kuyusu projesi {row.Status}", ct); await tx.CommitAsync(ct);
        }
        catch { db.ChangeTracker.Clear(); throw; }
    }

    private async Task SaveAsync(WaterProject row, string action, CancellationToken ct)
    {
        row.Revision = Guid.NewGuid();
        AuditHelper.Append(db, tenant, user, $"{action} ({row.Id})", "Projeler");
        try { await db.SaveChangesAsync(ct); } catch { db.ChangeTracker.Clear(); throw; }
    }
}
