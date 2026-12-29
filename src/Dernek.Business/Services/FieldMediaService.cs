using System.Data;
using System.Security.Cryptography;
using Dernek.Data.Persistence;
using Dernek.Data.Tenancy;
using Dernek.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Dernek.Business.Services;

public sealed record FieldMediaInput(Guid CommandId, Guid TaskId, string Mime, long Size, string Sha256);
public sealed record FieldUploadStatus(Guid Id, FieldMediaState State, List<int> Parts, string? Issue);
public sealed record FieldMediaReview(Guid Revision, Guid EvidenceId, FieldMediaState Decision);
public sealed record MediaFileResult(byte[] Bytes, string Mime);
public sealed record MediaDecisionRow(FieldMediaState Decision, DateTime RecordedUtc, string EvidenceTitle);
public sealed record ReviewMediaRow(Guid Id, Guid TaskId, FieldMediaState State, Guid Revision, string? Issue);

public sealed class FieldMediaService(DernekDbContext db, FieldStaffService staff, CampaignAnimalService registry, ITenantContext tenant, ICurrentUserContext user)
{
    public const int PartSize = 1024 * 1024;
    private const int MaxBytes = 50 * PartSize;
    private static string Hash(byte[] data) => Convert.ToHexString(SHA256.HashData(data));
    private async Task<OperationFieldTask> OwnTask(Guid id, long telegramId, Guid key, CancellationToken ct)
    {
        var members = staff.ActiveMemberships(id, telegramId).Where(g => g.VerifiedAtUtc != null);
        return await db.Set<OperationFieldTask>().AsNoTracking().SingleOrDefaultAsync(t => t.TenantId == id && t.Id == key &&
            t.State != FieldTaskState.Cancelled && members.Any(g => g.Id == t.GrantId &&
                g.OperationId == t.OperationId && g.SiteId == t.SiteId), ct) ?? throw new KeyNotFoundException();
    }

    private async Task<FieldMedia> OwnUpload(Guid id, long telegramId, Guid key, CancellationToken ct)
    {
        var media = await db.Set<FieldMedia>().AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == id && x.Id == key, ct) ?? throw new KeyNotFoundException();
        var task = await OwnTask(id, telegramId, media.TaskId, ct);
        if (task.GrantId != media.GrantId) throw new KeyNotFoundException();
        return media;
    }

    public Task<Guid> BeginAsync(Guid id, long telegramId, FieldMediaInput input, CancellationToken ct) =>
        CommandTransaction.RunAsync(db, input.CommandId, async () =>
    {
        var task = await OwnTask(id, telegramId, input.TaskId, ct);
        if (input.CommandId == Guid.Empty || input.Size is <= 0 or > MaxBytes || input.Sha256?.Length != 64 || !input.Sha256.All(Uri.IsHexDigit)
            || input.Mime is not ("image/jpeg" or "image/png" or "video/mp4" or "video/webm")) throw new InvalidOperationException("Medya biçimi veya boyutu geçersiz.");
        var hash = input.Sha256.ToUpperInvariant();
        var existing = await db.Set<FieldMedia>().AsNoTracking().Where(x => x.TenantId == id && (x.Id == input.CommandId ||
            x.TaskId == task.Id && x.GrantId == task.GrantId && x.ExpectedHash == hash))
            .OrderByDescending(x => x.Id == input.CommandId).FirstOrDefaultAsync(ct);
        if (existing != null)
        {
            if (existing.TaskId == task.Id && existing.GrantId == task.GrantId && existing.ExpectedHash == hash &&
                existing.ExpectedBytes == input.Size && existing.Mime == input.Mime)
            {
                if (existing.State != FieldMediaState.Uploading || existing.ExpiryUtc > DateTime.UtcNow) return existing.Id;
            }
            else throw new InvalidOperationException("Yükleme referansı kullanılmış.");
        }
        if (await db.Set<FieldMedia>().CountAsync(x => x.TenantId == id && x.GrantId == task.GrantId && x.State == FieldMediaState.Uploading && x.ExpiryUtc > DateTime.UtcNow, ct) >= 5)
            throw new InvalidOperationException("Önce açık yüklemeleri tamamlayın.");
        if (existing != null)
        {
            await db.Set<FieldMedia>().Where(x => x.TenantId == id && x.Id == existing.Id && x.State == FieldMediaState.Uploading)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.ExpiryUtc, DateTime.UtcNow.AddDays(1)), ct);
            return existing.Id;
        }
        db.Add(new FieldMedia { Id = input.CommandId, TenantId = id, Code = $"FM-{input.CommandId:N}", TaskId = task.Id, GrantId = task.GrantId!.Value,
            ExpectedBytes = input.Size, ExpectedHash = hash, Mime = input.Mime, ExpiryUtc = DateTime.UtcNow.AddDays(1) });
        await db.SaveChangesAsync(ct); return input.CommandId;
    }, ct);

    public async Task<FieldUploadStatus> StatusAsync(Guid id, long telegramId, Guid key, CancellationToken ct)
    {
        var row = await OwnUpload(id, telegramId, key, ct);
        var parts = await db.Set<FieldMediaPart>().Where(x => x.TenantId == id && x.MediaId == key).OrderBy(x => x.Number).Select(x => x.Number).ToListAsync(ct);
        return new(key, row.State, parts, row.Issue);
    }

    public Task PartAsync(Guid id, long telegramId, Guid key, int number, byte[] bytes, CancellationToken ct) =>
        CommandTransaction.RunAsync(db, key, async () =>
    {
        var row = await OwnUpload(id, telegramId, key, ct);
        if (number < 0 || row.State != FieldMediaState.Uploading || row.ExpiryUtc <= DateTime.UtcNow ||
            bytes.Length == 0 || bytes.Length != Math.Min(PartSize, row.ExpectedBytes - (long)number * PartSize)) throw new InvalidOperationException("Parça geçersiz.");
        var hash = Hash(bytes);
        var parts = db.Set<FieldMediaPart>();
        var prior = await parts.AsNoTracking().Where(x => x.TenantId == id && x.MediaId == key && x.Number == number).Select(x => x.Hash).SingleOrDefaultAsync(ct);
        if (prior == hash) return key;
        if (prior != null) throw new InvalidOperationException("Aynı sıra için farklı içerik.");
        parts.Add(new FieldMediaPart { TenantId = id, MediaId = key, Number = number, Code = $"PART-{Guid.NewGuid():N}", Bytes = bytes, Hash = hash });
        await db.SaveChangesAsync(ct);
        return key;
    }, ct);

    public Task CompleteAsync(Guid id, long telegramId, Guid key, CancellationToken ct) =>
        CommandTransaction.RunAsync(db, key, async () =>
    {
        var row = await OwnUpload(id, telegramId, key, ct);
        if (row.State is FieldMediaState.Failed or FieldMediaState.Rejected or FieldMediaState.Withdrawn)
            throw new InvalidOperationException("Medya kaydı yönetici incelemesi gerektiriyor.");
        if (row.State != FieldMediaState.Uploading) return key;
        if (row.ExpiryUtc <= DateTime.UtcNow || await db.Set<FieldMediaPart>().CountAsync(x => x.TenantId == id && x.MediaId == key, ct)
            != (row.ExpectedBytes + PartSize - 1) / PartSize) throw new InvalidOperationException("Eksik veya süresi dolmuş yükleme.");
        await db.Set<FieldMedia>().Where(x => x.TenantId == id && x.Id == key && x.State == FieldMediaState.Uploading)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.State, FieldMediaState.Queued).SetProperty(x => x.Revision, Guid.NewGuid()), ct);
        return key;
    }, ct);

    public async Task<List<ReviewMediaRow>> ListAsync(Guid operation, CancellationToken ct = default)
    {
        var (id, _) = await registry.ScopeAsync(ct);
        await registry.EnsureOperationScopeAsync(id, operation, ct);
        return await db.Set<FieldMedia>().AsNoTracking().Where(m => m.TenantId == id &&
            db.Set<OperationFieldTask>().Any(t => t.TenantId == id && t.Id == m.TaskId && t.OperationId == operation))
            .OrderByDescending(x => x.CreatedAtUtc).Select(x => new ReviewMediaRow(x.Id, x.TaskId, x.State, x.Revision, x.Issue)).ToListAsync(ct);
    }

    private async Task<(FieldMedia Row, OperationFieldTask Task, Guid Actor)> AdminAsync(Guid key, CancellationToken ct)
    {
        var (id, actor) = await registry.ScopeAsync(ct);
        await PermissionPolicy.EnsureAsync(db, id, actor, PermissionArea.Privacy, ct);
        var media = await db.Set<FieldMedia>().SingleOrDefaultAsync(x => x.TenantId == id && x.Id == key, ct) ?? throw new KeyNotFoundException();
        await db.Entry(media).ReloadAsync(ct);
        var task = await db.Set<OperationFieldTask>().AsNoTracking().SingleAsync(x => x.TenantId == id && x.Id == media.TaskId, ct);
        await registry.EnsureOperationScopeAsync(id, task.OperationId, ct);
        return (media, task, actor);
    }

    public async Task<MediaFileResult> PreviewAsync(Guid key, CancellationToken ct = default)
    {
        var (media, _, _) = await AdminAsync(key, ct);
        return await FileAsync(media.TenantId, key, ct);
    }

    internal Task<MediaFileResult> FileAsync(Guid id, Guid key, CancellationToken ct) =>
        VerifiedFileAsync(db.Set<FieldMediaFile>().AsNoTracking().Where(x => x.TenantId == id && x.MediaId == key), ct);

    internal static async Task<MediaFileResult> VerifiedFileAsync(IQueryable<FieldMediaFile> files, CancellationToken ct)
    {
        var file = await files.Select(f => new { f.Bytes, f.Mime, f.Hash }).SingleOrDefaultAsync(ct);
        if (file == null || file.Bytes.Length is < 12 or > MaxBytes ||
            !string.Equals(Hash(file.Bytes), file.Hash, StringComparison.OrdinalIgnoreCase))
            throw new KeyNotFoundException();
        var valid = file.Mime switch
        {
            "image/jpeg" => file.Bytes[0] == 0xff && file.Bytes[1] == 0xd8 && file.Bytes[^2] == 0xff && file.Bytes[^1] == 0xd9,
            "video/mp4" => file.Bytes.AsSpan(4, 4).SequenceEqual("ftyp"u8),
            _ => false
        };
        return valid ? new(file.Bytes, file.Mime) : throw new KeyNotFoundException();
    }

    public async Task RetryAsync(Guid key, Guid revision, CancellationToken ct = default)
    {
        var (media, _, _) = await AdminAsync(key, ct);
        if (media.State != FieldMediaState.Failed || media.Revision != revision)
            throw new InvalidOperationException("Yeniden işleme için güncel bir hata kaydı gereklidir.");
        media.State = FieldMediaState.Queued;
        media.Issue = null;
        media.Revision = Guid.NewGuid();
        AuditHelper.Append(db, tenant, user, $"Medya yeniden işleme alındı ({key})", "Saha Belgeleri");
        try { await db.SaveChangesAsync(ct); }
        catch { db.ChangeTracker.Clear(); throw; }
    }

    public async Task<List<FieldOption>> RecipientsAsync(Guid key, CancellationToken ct = default)
    {
        var (media, _, _) = await AdminAsync(key, ct);
        if (media.State != FieldMediaState.Published) throw new InvalidOperationException("Önce medya yayını onaylanmalıdır.");
        var id = media.TenantId;
        var orders = db.CampaignOrders.Where(o => o.TenantId == id && o.Status == CampaignOrderStatus.Settled && o.FundingIssue == null &&
            (db.Set<FieldMediaWaterOrder>().Any(w => w.TenantId == id && w.OrderId == o.Id && w.MediaId == key) ||
            db.CampaignShares.Any(s => s.TenantId == id && s.OrderId == o.Id &&
                db.Set<FieldMediaShare>().Any(l => l.TenantId == id && l.ShareId == s.Id && l.MediaId == key))));
        return await db.Donors.AsNoTracking().Where(d => d.TenantId == id && orders.Any(o => o.DonorId == d.Id))
            .OrderBy(d => d.Name).ThenBy(d => d.Id).Select(d => new FieldOption(d.Id, d.Name)).ToListAsync(ct);
    }

    public async Task<List<MediaDecisionRow>> DecisionsAsync(Guid key, CancellationToken ct = default)
    {
        var (row, _, _) = await AdminAsync(key, ct);
        return await (from decision in db.Set<FieldMediaDecision>().AsNoTracking()
                      join evidence in db.EvidenceDocuments on new { decision.TenantId, Id = decision.EvidenceId }
                          equals new { evidence.TenantId, evidence.Id }
                      where decision.TenantId == row.TenantId && decision.MediaId == key
                      orderby decision.CreatedAtUtc, decision.Id
                      select new MediaDecisionRow(decision.Decision, decision.CreatedAtUtc, evidence.Title)).ToListAsync(ct);
    }

    public async Task DecideAsync(Guid key, FieldMediaReview input, CancellationToken ct = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            var (row, task, actor) = await AdminAsync(key, ct);
            if (row.State == input.Decision && row.ReviewedBy == actor && row.ReviewEvidenceId == input.EvidenceId) return;
            if (row.Revision != input.Revision || !await db.EvidenceDocuments.AnyAsync(x => x.TenantId == row.TenantId && x.Id == input.EvidenceId, ct))
                throw new InvalidOperationException("Güncel kayıt ve inceleme belgesi gereklidir.");
            if (input.Decision is FieldMediaState.PrivacyApproved or FieldMediaState.Published)
            {
                if (task.GrantId != row.GrantId)
                    throw new InvalidOperationException("Dosyanın saha görevi ve personel ataması uyuşmuyor.");
                try { await FileAsync(row.TenantId, key, ct); }
                catch (KeyNotFoundException) { throw new InvalidOperationException("İşlenmiş dosya ve dosya özeti doğrulanamadı."); }
            }
            if (input.Decision == FieldMediaState.Published && row.State == FieldMediaState.PrivacyApproved &&
                row.PrivacyReviewerId.HasValue && row.PrivacyReviewerId != actor && row.PrivacyEvidenceId.HasValue &&
                task.State == FieldTaskState.Approved)
            {
                if (task.WaterStageId.HasValue)
                {
                    var project = await db.Set<WaterStage>().Where(x => x.TenantId == row.TenantId && x.Id == task.WaterStageId && x.ApprovedAtUtc != null)
                        .Select(x => x.WaterProjectId).SingleAsync(ct);
                    var orders = await db.CampaignOrders.Where(x => x.TenantId == row.TenantId && x.WaterProjectId == project && x.Status == CampaignOrderStatus.Settled)
                        .Select(x => x.Id).ToListAsync(ct);
                    if (orders.Count == 0) throw new InvalidOperationException("Teyitli proje katkısı bulunamadı.");
                    foreach (var order in orders) db.Add(new FieldMediaWaterOrder { TenantId = row.TenantId, MediaId = key, OrderId = order, Code = $"MW-{Guid.NewGuid():N}" });
                }
                else
                {
                    var shares = (await ShareLifecycle.TaskPlacementsAsync(db, task, ct)).Keys.ToList();
                    if (shares.Count == 0 || shares.Count != await db.CampaignShares.CountAsync(s => s.TenantId == row.TenantId &&
                        shares.Contains(s.Id) && s.Order.Status == CampaignOrderStatus.Settled && s.Order.FundingIssue == null &&
                        !db.CampaignOrderRefunds.Any(r => r.TenantId == row.TenantId && r.Payment.OrderId == s.OrderId &&
                            r.Status == OrderRefundStatus.Pending), ct))
                        throw new InvalidOperationException("Tüm hisselerin kesinleşmiş dağıtımı ve ödeme durumu doğrulanmalıdır.");
                    foreach (var share in shares)
                        db.Add(new FieldMediaShare { TenantId = row.TenantId, MediaId = key, ShareId = share, Code = $"MS-{Guid.NewGuid():N}" });
                }
            }
            else if (row.State == FieldMediaState.Review && input.Decision == FieldMediaState.PrivacyApproved)
            {
                row.PrivacyReviewerId = actor;
                row.PrivacyEvidenceId = input.EvidenceId;
            }
            else if (!(row.State is (FieldMediaState.PrivacyApproved or FieldMediaState.Review) && input.Decision == FieldMediaState.Rejected
                || row.State == FieldMediaState.Published && input.Decision == FieldMediaState.Withdrawn)) throw new InvalidOperationException("Medya geçişi geçersiz.");
            db.Add(new FieldMediaDecision { TenantId = row.TenantId, MediaId = key, ActorId = actor,
                Code = $"MD-{Guid.NewGuid():N}", EvidenceId = input.EvidenceId, InputRevision = row.Revision,
                PreviousState = row.State, Decision = input.Decision });
            row.State = input.Decision; row.ReviewedBy = actor; row.ReviewEvidenceId = input.EvidenceId; row.ReviewedAtUtc = DateTime.UtcNow; row.Revision = Guid.NewGuid();
            AuditHelper.Append(db, tenant, user, $"Görev medyası {row.State} ({key})", "Saha Belgeleri");
            await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        }
        catch { db.ChangeTracker.Clear(); throw; }
    }
}
