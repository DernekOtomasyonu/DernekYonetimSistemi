using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using Dernek.Common.Enums;
using Dernek.Data.Persistence;
using Dernek.Data.Tenancy;
using Dernek.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Dernek.Business.Services;

public sealed record CampaignOperationInput(Guid CommandId, Guid? ExistingCampaignId, string Title, CampaignAidKind AidKind,
    DateTime StartUtc, DateTime EndUtc, string? Country, string? Region, decimal TargetTry, int? CapacityUnits, Guid? SeasonId = null, Guid? RegionId = null);
public sealed record CampaignOperationReview(Guid Revision, Guid EvidenceId, string? Reason = null);
public sealed record CampaignOperationRow(Guid Id, Guid CampaignId, string Title, CampaignAidKind AidKind,
    DateTime StartUtc, DateTime EndUtc, string? Country, string? Region, decimal TargetTry, decimal RaisedTry,
    int? CapacityUnits, CampaignOperationStatus Status, Guid Revision, Guid CreatedBy, Guid? SeasonId = null, Guid? RegionId = null);

public sealed class CampaignOperationService(DernekDbContext db, ITenantContext tenant, ICurrentUserContext user)
{
    private Task<(Guid Tenant, Guid Actor)> ScopeAsync(CancellationToken ct) =>
        PermissionPolicy.FinanceScopeAsync(db, tenant, user, ct);


    public async Task<List<CampaignOperationRow>> ListAsync(CancellationToken ct = default)
    {
        var (id, _) = await ScopeAsync(ct);
        return await db.CampaignOperations.AsNoTracking().Where(x => x.TenantId == id)
            .OrderByDescending(x => x.CreatedAtUtc).Select(x => new CampaignOperationRow(x.Id, x.CampaignId,
                x.Campaign.Title, x.AidKind, x.StartUtc, x.EndUtc, x.Campaign.Country, x.Campaign.Region,
                x.Campaign.TargetTry, x.Campaign.RaisedTry, x.CapacityUnits, x.Status, x.Revision, x.CreatedBy, x.SeasonId, x.RegionId)).ToListAsync(ct);
    }

    private static void Validate(CampaignOperationInput input)
    {
        if (input.CommandId == Guid.Empty || string.IsNullOrWhiteSpace(input.Title) || input.Title.Trim().Length > 256 ||
            !Enum.IsDefined(input.AidKind) || input.StartUtc.Kind != DateTimeKind.Utc || input.EndUtc.Kind != DateTimeKind.Utc ||
            input.EndUtc <= input.StartUtc || input.TargetTry <= 0 || input.TargetTry > 9999999999999999m ||
            decimal.Round(input.TargetTry, 2) != input.TargetTry || input.CapacityUnits is <= 0 ||
            input.Country?.Length > 100 || input.Region?.Length > 150)
            throw new InvalidOperationException("Kampanya adı, tarih aralığı, hedef ve kapasite bilgilerini kontrol ediniz.");
    }

    private static string CreationHash(CampaignOperationInput input) => Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new
    {
        input.ExistingCampaignId, Title = input.Title.Trim(), input.AidKind, input.StartUtc, input.EndUtc,
        Country = input.Country?.Trim(), Region = input.Region?.Trim(), Target = input.TargetTry.ToString("F2", CultureInfo.InvariantCulture),
        input.CapacityUnits, input.SeasonId, input.RegionId
    })));

    private async Task<CampaignOperationInput> ResolveRegionAsync(Guid id, CampaignOperationInput input, CancellationToken ct)
    {
        if (input.RegionId is not { } regionId) return input;
        var region = await db.OperationRegions.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == id && x.Id == regionId, ct)
            ?? throw new InvalidOperationException("Seçilen bölge bulunamadı.");
        return input with { Country = region.CountryCode, Region = region.Name };
    }

    private async Task<CampaignSeason?> ValidateSeasonAsync(Guid id, CampaignOperationInput input, CancellationToken ct)
    {
        if (input.SeasonId is not { } seasonId) return null;
        var season = await db.CampaignSeasons.SingleOrDefaultAsync(x=>x.TenantId==id&&x.Id==seasonId&&x.Status!=CampaignSeasonStatus.Closed&&x.StartUtc<=input.StartUtc&&x.EndUtc>=input.EndUtc,ct);
        if (season is null)
            throw new InvalidOperationException("Geçerli bir dönem seçiniz; kampanya tarihleri dönem içinde olmalıdır.");
        // Dönem kapanışı veya tarih değişikliği ile paralel kampanya yazımı çakışmalıdır.
        return season;
    }
    public async Task<Guid> CreateAsync(CampaignOperationInput input, CancellationToken ct = default)
    {
        var (id, actor) = await ScopeAsync(ct);
        input = await ResolveRegionAsync(id, input, ct);
        Validate(input);
        var hash = CreationHash(input);
        var prior = await db.CampaignOperations.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == id && x.Id == input.CommandId, ct);
        if (prior != null)
        {
            if (prior.CreatedBy != actor || prior.CreationHash != hash)
                throw new InvalidOperationException("İşlem kimliği farklı veya doğrulanamayan bir kayıt için kullanılmış.");
            return prior.Id;
        }
        var season = await ValidateSeasonAsync(id,input,ct);
        Campaign campaign;
        if (input.ExistingCampaignId is { } existing)
        {
            campaign = await db.Campaigns.SingleOrDefaultAsync(x => x.TenantId == id && x.Id == existing, ct)
                ?? throw new KeyNotFoundException();
            if (campaign.Title != input.Title.Trim() || campaign.TargetTry != input.TargetTry ||
                campaign.Country != input.Country?.Trim() || campaign.Region != input.Region?.Trim())
                throw new InvalidOperationException("Mevcut kampanyanın adı, konumu ve hedefi eşleşmelidir.");
            if (campaign.ClosedAtUtc.HasValue || await db.Donations.AnyAsync(x => x.TenantId == id && x.CampaignId == existing, ct))
                throw new InvalidOperationException("Kapalı veya bağış hareketi olan kampanya taslağa dönüştürülemez.");
            if (await db.CampaignOperations.AnyAsync(x => x.TenantId == id && x.CampaignId == existing, ct))
                throw new InvalidOperationException("Kampanya zaten Operasyon kapsamında.");
        }
        else
        {
            campaign = new Campaign { TenantId = id, Code = $"OP-{Guid.NewGuid():N}", Title = input.Title.Trim(),
                Category = input.AidKind.ToString(), Country = input.Country?.Trim(), Region = input.Region?.Trim(),
                TargetTry = input.TargetTry };
            db.Campaigns.Add(campaign);
        }
        var record = new CampaignOperation { Id = input.CommandId, TenantId = id, Code = $"OP-{input.CommandId:N}",
            Campaign = campaign, CampaignId = campaign.Id, SeasonId = input.SeasonId, RegionId = input.RegionId, AidKind = input.AidKind, StartUtc = input.StartUtc,
            EndUtc = input.EndUtc, CapacityUnits = input.CapacityUnits, CreatedBy = actor, CreationHash = hash };
        if (season is not null) season.Revision=Guid.NewGuid();
        db.CampaignOperations.Add(record);
        OperationOutbox.Append(db, id, actor, record.Id, record.Revision, OperationEventKind.CampaignCreated);
        AuditHelper.Append(db, tenant, user, $"{record.Id} taslak oluşturuldu", "Operasyon");
        await PersistAsync(ct);
        return record.Id;
    }

    private async Task<CampaignOperation> FindAsync(Guid id, Guid recordId, Guid revision, CancellationToken ct)
    {
        var row = await db.CampaignOperations.Include(x => x.Campaign).SingleOrDefaultAsync(x => x.TenantId == id && x.Id == recordId, ct)
            ?? throw new KeyNotFoundException();
        if (row.Revision != revision) throw new InvalidOperationException("Kayıt değişmiş. Listeyi yenileyiniz.");
        return row;
    }

    public async Task UpdateAsync(Guid recordId, Guid revision, CampaignOperationInput input, CancellationToken ct = default)
    {
        var (id, _) = await ScopeAsync(ct);
        input = await ResolveRegionAsync(id, input, ct);
        Validate(input);
        var row = await FindAsync(id, recordId, revision, ct);
        if (row.Status != CampaignOperationStatus.Draft) throw new InvalidOperationException("Yalnız taslak düzenlenebilir.");
        if(await db.CampaignPrices.AnyAsync(x=>x.TenantId==id&&x.Product.OperationId==recordId&&(x.StartUtc<input.StartUtc||x.EndUtc>input.EndUtc),ct))
            throw new InvalidOperationException("Fiyat sürümlerinin tarihleri kampanya aralığı dışında bırakılamaz.");
        var season = await ValidateSeasonAsync(id,input,ct);
        if (season is not null) season.Revision=Guid.NewGuid();
        row.Campaign.Title = input.Title.Trim(); row.Campaign.Country = input.Country?.Trim(); row.Campaign.Region = input.Region?.Trim();
        row.Campaign.TargetTry = input.TargetTry; row.Campaign.Category = input.AidKind.ToString();
        row.SeasonId = input.SeasonId; row.RegionId = input.RegionId; row.AidKind = input.AidKind; row.StartUtc = input.StartUtc; row.EndUtc = input.EndUtc; row.CapacityUnits = input.CapacityUnits;
        await SaveAsync(row, "taslak güncellendi", OperationEventKind.CampaignUpdated, ct);
    }

    public async Task ApproveAsync(Guid recordId, CampaignOperationReview review, CancellationToken ct = default)
    {
        var (id, actor) = await ScopeAsync(ct);
        await PermissionPolicy.EnsureAsync(db, id, actor, PermissionArea.Compliance, ct);
        var row = await FindAsync(id, recordId, review.Revision, ct);
        if (row.CreatedBy == actor || row.Status != CampaignOperationStatus.Draft || row.EndUtc <= DateTime.UtcNow)
            throw new InvalidOperationException("Geçerli taslak bağımsız bir yönetici tarafından onaylanmalıdır.");
        if(row.SeasonId is { } season && !await db.CampaignSeasons.AnyAsync(x=>x.TenantId==id&&x.Id==season&&x.Status==CampaignSeasonStatus.Active,ct))
            throw new InvalidOperationException("Önce kampanya dönemi onaylanmalıdır.");
        var c = row.Campaign;
        if (c.ClosedAtUtc.HasValue || c.RequiresCollectionPermit is null || c.PermitEvidenceId is null ||
            c.RequiresCollectionPermit == true && (string.IsNullOrWhiteSpace(c.PermitNumber) || c.PermitStartUtc is null ||
            c.PermitEndUtc is null || c.PermitStartUtc.Value.Date > row.StartUtc.Date || c.PermitEndUtc.Value.Date < row.EndUtc.Date))
            throw new InvalidOperationException("Kampanya dönemini kapsayan izin değerlendirmesi gereklidir.");
        if (!await db.EvidenceDocuments.AnyAsync(x => x.TenantId == id && x.Id == review.EvidenceId, ct) ||
            !await db.EvidenceDocuments.AnyAsync(x => x.TenantId == id && x.Id == c.PermitEvidenceId, ct))
            throw new InvalidOperationException("Onay ve izin belgeleri arşivde bulunmalıdır.");
        row.Status = CampaignOperationStatus.Active; row.ApprovedBy = actor; row.ApprovedAtUtc = DateTime.UtcNow; row.ApprovalEvidenceId = review.EvidenceId;
        await SaveAsync(row, "onaylandı", OperationEventKind.CampaignApproved, ct);
    }

    public async Task CloseAsync(Guid recordId, CampaignOperationReview review, CancellationToken ct = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        var (id, _) = await ScopeAsync(ct);
        var row = await FindAsync(id, recordId, review.Revision, ct);
        if (row.Status != CampaignOperationStatus.Active || string.IsNullOrWhiteSpace(review.Reason) || review.Reason.Length > 500 ||
            !await db.EvidenceDocuments.AnyAsync(x => x.TenantId == id && x.Id == review.EvidenceId, ct) ||
            await db.Donations.AnyAsync(x => x.TenantId == id && x.CampaignId == row.CampaignId && x.Status == DonationStatus.PendingReconciliation, ct))
            throw new InvalidOperationException("Kapanış gerekçesi, belge ve tamamlanmış mutabakat gereklidir.");
        var orders = db.CampaignOrders.Where(x => x.TenantId == id && x.OperationId == recordId);
        if (await orders.AnyAsync(x => x.Status == CampaignOrderStatus.Open || x.FundingIssue != null, ct) ||
            await db.CampaignOrderRefunds.AnyAsync(x => x.TenantId == id && x.Payment.Order.OperationId == recordId &&
                x.Status == OrderRefundStatus.Pending, ct))
            throw new InvalidOperationException("Açık sipariş, kapasite sorunu veya bekleyen iade kapanmadan kampanya kapatılamaz.");
        if (row.AidKind == CampaignAidKind.Qurbani)
        {
            var completed = ShareLifecycle.Placements(db, id).Where(p => p.OperationId == recordId &&
                db.Set<OperationFieldTask>().Any(t => t.TenantId == id && t.OperationId == recordId && t.PlanId == p.PlanId &&
                    t.AnimalId == p.AnimalId && t.State == FieldTaskState.Approved));
            var lines = db.CampaignOrderLines.Where(l => l.TenantId == id && l.OperationId == recordId);
            if (await orders.AnyAsync(o => o.Status == CampaignOrderStatus.Settled &&
                    !lines.Any(l => l.OrderId == o.Id), ct) ||
                await lines.AnyAsync(l => l.Order.Status == CampaignOrderStatus.Settled && (l.Quantity <= 0 ||
                    l.Quantity != db.CampaignShares.Count(s => s.TenantId == id && s.OrderId == l.OrderId && s.OrderLineId == l.Id &&
                        completed.Any(p => p.ShareId == s.Id))), ct) ||
                await db.Set<OperationFieldTask>().AnyAsync(t => t.TenantId == id && t.OperationId == recordId &&
                    t.State != FieldTaskState.Approved && t.State != FieldTaskState.Cancelled, ct))
                throw new InvalidOperationException("Tüm ödenmiş hisselerin saha dağıtımı ve görev onayları tamamlanmalıdır.");
        }
        row.Status = CampaignOperationStatus.Closed; row.CloseReason = review.Reason.Trim();
        row.Campaign.ClosedAtUtc = DateTime.UtcNow; row.Campaign.CloseoutEvidenceId = review.EvidenceId;
        await SaveAsync(row, "kapatıldı", OperationEventKind.CampaignClosed, ct);
        await tx.CommitAsync(ct);
    }

    private async Task PersistAsync(CancellationToken ct)
    {
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException) { db.ChangeTracker.Clear(); throw; }
    }

    private async Task SaveAsync(CampaignOperation row, string action, OperationEventKind kind, CancellationToken ct)
    {
        row.Revision = Guid.NewGuid();
        OperationOutbox.Append(db, row.TenantId, user.UserId ?? throw new UnauthorizedAccessException(), row.Id, row.Revision, kind);
        AuditHelper.Append(db, tenant, user, $"{row.Id} {action}", "Operasyon");
        await PersistAsync(ct);
    }
}
