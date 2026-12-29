using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Dernek.Common.Enums;
using Dernek.Domain.Entities;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

namespace Dernek.Business.Services;

public sealed record TemplateInput(Guid CommandId, OperationEventKind Kind, string Locale, string Body);
public sealed record FieldDeliveryRow(Guid Id, string State, int Attempts, DateTime CreatedAtUtc);

public sealed partial class TelegramService
{
    public async Task<List<TelegramFieldTemplate>> TemplatesAsync(CancellationToken ct = default)
    {
        var id = await AdminAsync(ct);
        return await db.Set<TelegramFieldTemplate>().AsNoTracking().Where(x=>x.TenantId==id).OrderByDescending(x=>x.CreatedAtUtc).ToListAsync(ct);
    }

    public async Task<Guid> DraftTemplateAsync(TemplateInput input, CancellationToken ct = default)
    {
        var id = await AdminAsync(ct); var actor = user.UserId!.Value;
        var body = input.Body?.Trim() ?? "";
        if (input.CommandId == Guid.Empty || input.Kind is not (OperationEventKind.FieldTaskAssigned or OperationEventKind.FieldTaskReviewed or OperationEventKind.FieldTaskReminder)
            || input.Locale is not ("tr" or "en") || body.Length is < 1 or > 1000) throw new InvalidOperationException("Dil, olay ve bildirim metni gereklidir.");
        var rows = db.Set<TelegramFieldTemplate>();
        var prior = await rows.AsNoTracking().SingleOrDefaultAsync(x=>x.TenantId==id && x.Id==input.CommandId,ct);
        if(prior!=null)
        {
            if(prior.CreatedBy==actor && prior.Kind==input.Kind && prior.Locale==input.Locale && prior.Body==body)return prior.Id;
            throw new InvalidOperationException("Komut kullanılmış.");
        }
        var version=await rows.Where(x=>x.TenantId==id && x.Kind==input.Kind && x.Locale==input.Locale).MaxAsync(x=>(int?)x.Version,ct)??0;
        rows.Add(new TelegramFieldTemplate{TenantId=id,Id=input.CommandId,Code=$"NT-{input.CommandId:N}",Kind=input.Kind,Locale=input.Locale,Body=body,CreatedBy=actor,Version=version+1});
        AuditHelper.Append(db,tenant,user,"Bildirim şablonu hazırlandı","Telegram");
        try{await db.SaveChangesAsync(ct);}catch{db.ChangeTracker.Clear();throw;}
        return input.CommandId;
    }

    public async Task ApproveTemplateAsync(Guid key, Guid revision, CancellationToken ct = default)
    {
        var id=await AdminAsync(ct); var actor=user.UserId!.Value;
        await using var tx=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable,ct);
        try
        {
            var rows=db.Set<TelegramFieldTemplate>();
            var row=await rows.SingleOrDefaultAsync(x=>x.TenantId==id && x.Id==key,ct)??throw new KeyNotFoundException();
            await db.Entry(row).ReloadAsync(ct);
            if(row.Active && row.ApprovedBy==actor)return;
            if(row.CreatedBy==actor || row.ApprovedAtUtc.HasValue || row.Revision!=revision)throw new InvalidOperationException("Bağımsız ve güncel onay gereklidir.");
            await rows.Where(x=>x.TenantId==id && x.Kind==row.Kind && x.Locale==row.Locale && x.Active).ExecuteUpdateAsync(s=>s.SetProperty(x=>x.Active,false),ct);
            row.Active=true;row.ApprovedBy=actor;row.ApprovedAtUtc=DateTime.UtcNow;row.Revision=Guid.NewGuid();
            AuditHelper.Append(db,tenant,user,"Bildirim şablonu onaylandı","Telegram");
            await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
        }catch{db.ChangeTracker.Clear();throw;}
    }

    public async Task<List<FieldDeliveryAttempt>> AttemptsAsync(Guid key, CancellationToken ct=default)
    {
        var id=await AdminAsync(ct);
        return await db.Set<FieldDeliveryAttempt>().AsNoTracking().Where(x=>x.TenantId==id && x.EventId==key).OrderBy(x=>x.CreatedAtUtc).ToListAsync(ct);
    }

    public async Task SuppressAsync(Guid key, CancellationToken ct=default)
    {
        var id=await AdminAsync(ct);
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        var changed=await db.OperationEvents.Where(x=>x.TenantId==id && x.Id==key && (x.Kind==OperationEventKind.FieldTaskAssigned || x.Kind==OperationEventKind.FieldTaskReviewed || x.Kind==OperationEventKind.FieldTaskReminder)
            && x.ProcessedAtUtc==null && (x.DeliveryStatus==null || x.DeliveryStatus=="Failed")).ExecuteUpdateAsync(s=>s.SetProperty(x=>x.DeliveryStatus,"Suppressed").SetProperty(x=>x.ProcessedAtUtc,DateTime.UtcNow),ct);
        if(changed==0)throw new InvalidOperationException("Gönderim durdurulamıyor.");
        AuditHelper.Append(db,tenant,user,$"Bildirim gönderimi durduruldu ({key})","Telegram");await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
    }

    public sealed record ConnectionStatus(bool Enabled, bool HasAddress, bool MenuMatches, bool WebhookMatches,
        bool CanReceiveUpdates, int PendingUpdates);

    public async Task<ConnectionStatus> CheckConnectionAsync(CancellationToken ct = default)
    {
        var id = await AdminAsync(ct);
        var settings = await db.TelegramSettings.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == id, ct)
            ?? throw new InvalidOperationException("Önce derneğin Telegram botunu kaydedin.");
        var token = _protector.Unprotect(settings.ProtectedBotToken);
        var menu = await CallAsync(token, "getChatMenuButton", null, ct);
        var webhook = await CallAsync(token, "getWebhookInfo", null, ct);
        var address = settings.MiniAppUrl.TrimEnd('/');
        var hasAddress = address.Length > 0;
        var menuMatches = hasAddress && menu.TryGetProperty("web_app", out var app)
            && app.TryGetProperty("url", out var url) && url.GetString()?.TrimEnd('/') == address;
        var hookMatches = hasAddress && webhook.TryGetProperty("url", out var hook) && hook.GetString() == address + "/updates";
        var pending = webhook.TryGetProperty("pending_update_count", out var count) && count.TryGetInt32(out var value) ? value : 0;
        return new(settings.Enabled, hasAddress, menuMatches, hookMatches,
            settings.Enabled && hookMatches && settings.WebhookSecretHash != null && settings.FieldNotificationsSinceUtc.HasValue, pending);
    }

    public async Task<DateTime?> FieldWebhookDateAsync(CancellationToken ct = default)
    {
        var id = await AdminAsync(ct);
        return await db.TelegramSettings.AsNoTracking().Where(x => x.TenantId == id).Select(x => x.FieldNotificationsSinceUtc).SingleOrDefaultAsync(ct);
    }

    public async Task ConfigureFieldWebhookAsync(bool enable, CancellationToken ct = default)
    {
        var id = await AdminAsync(ct);
        var settings = await db.TelegramSettings.SingleOrDefaultAsync(x => x.TenantId == id, ct) ?? throw new InvalidOperationException("Bot kurulmamış.");
        var token = _protector.Unprotect(settings.ProtectedBotToken);
        if (enable)
        {
            if (!settings.Enabled || settings.VerifiedAtUtc == null || !Uri.TryCreate(settings.MiniAppUrl, UriKind.Absolute, out var url) || url.Scheme != "https")
                throw new InvalidOperationException("Doğrulanmış etkin bot ve HTTPS adresi gerekli.");
            var secret = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            var result = await CallAsync(token, "setWebhook", new { url = settings.MiniAppUrl.TrimEnd('/') + "/updates",
                secret_token = secret, allowed_updates = new[] { "message" } }, ct);
            if (result.ValueKind != JsonValueKind.True) throw new InvalidOperationException("Webhook teyit edilmedi.");
            settings.WebhookSecretHash = Convert.ToHexString(SHA256.HashData(Encoding.ASCII.GetBytes(secret)));
            settings.FieldNotificationsSinceUtc = DateTime.UtcNow;
        }
        else
        {
            var result = await CallAsync(token, "deleteWebhook", new { drop_pending_updates = false }, ct);
            if (result.ValueKind != JsonValueKind.True) throw new InvalidOperationException("Telegram bağlantının kaldırıldığını doğrulamadı.");
            settings.WebhookSecretHash = null; settings.FieldNotificationsSinceUtc = null;
        }
        AuditHelper.Append(db, tenant, user, "Telegram saha bağlantısı güncellendi", "Telegram");
        await db.SaveChangesAsync(ct);
    }

    public async Task AcceptUpdateAsync(string slug, string secret, JsonElement update, CancellationToken ct)
    {
        if (secret.Length != 64) throw new UnauthorizedAccessException();
        var setting = await db.TelegramSettings.AsNoTracking().SingleOrDefaultAsync(s => s.Enabled && s.WebhookSecretHash != null &&
            db.Tenants.Any(t => t.Id == s.TenantId && t.Slug == slug && t.Status == TenantStatus.Active), ct) ?? throw new UnauthorizedAccessException();
        var digest = SHA256.HashData(Encoding.ASCII.GetBytes(secret));
        if (!CryptographicOperations.FixedTimeEquals(Convert.FromHexString(setting.WebhookSecretHash!), digest)) throw new UnauthorizedAccessException();
        if (!update.TryGetProperty("update_id", out var number) || !number.TryGetInt64(out var seq) || seq <= 0 ||
            !update.TryGetProperty("message", out var msg) || !msg.TryGetProperty("chat", out var chat) ||
            !chat.TryGetProperty("type", out var type) || type.GetString() != "private" || !chat.TryGetProperty("id", out var chatId) ||
            !chatId.TryGetInt64(out var uid) || !msg.TryGetProperty("from", out var sender) || !sender.TryGetProperty("id", out var from)
            || !from.TryGetInt64(out var senderId) || uid != senderId) return;
        var staffId = await db.Set<FieldStaffGrant>().AsNoTracking().Where(g => g.TenantId == setting.TenantId && g.ExpectedTelegramId == uid &&
            g.RevokedAtUtc == null && g.VerifiedAtUtc != null && db.HrStaff.Any(h => h.TenantId == g.TenantId && h.Id == g.StaffId && h.Status == HrStatus.Active))
            .Select(g => (Guid?)g.StaffId).FirstOrDefaultAsync(ct);
        if (staffId == null) return;
        var inbox = db.Set<TelegramFieldUpdate>();
        if (await inbox.AnyAsync(x => x.TenantId == setting.TenantId && x.BotId == setting.BotId && x.UpdateNumber == seq, ct)) return;
        var kind = "Message"; string? file = null;
        if (msg.TryGetProperty("video", out var video) && video.TryGetProperty("file_id", out var videoId)) { kind = "Video"; file = videoId.GetString(); }
        else if (msg.TryGetProperty("photo", out var photo) && photo.ValueKind == JsonValueKind.Array && photo.GetArrayLength() > 0
            && photo[photo.GetArrayLength()-1].TryGetProperty("file_id", out var photoId)) { kind = "Photo"; file = photoId.GetString(); }
        inbox.Add(new TelegramFieldUpdate { TenantId = setting.TenantId, Code = $"TG-{Guid.NewGuid():N}", BotId = setting.BotId,
            UpdateNumber = seq, StaffId = staffId.Value, Kind = kind, ProtectedFileReference = file == null ? null : _protector.Protect(file) });
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException)
        {
            db.ChangeTracker.Clear();
            if (!await inbox.AnyAsync(x => x.TenantId == setting.TenantId && x.BotId == setting.BotId && x.UpdateNumber == seq, ct)) throw;
        }
    }

    public async Task<List<FieldDeliveryRow>> FieldDeliveriesAsync(CancellationToken ct = default)
    {
        var id = await AdminAsync(ct);
        return await db.OperationEvents.AsNoTracking().Where(x => x.TenantId == id && (x.Kind == OperationEventKind.FieldTaskAssigned || x.Kind == OperationEventKind.FieldTaskReviewed || x.Kind == OperationEventKind.FieldTaskReminder))
            .OrderByDescending(x => x.CreatedAtUtc).Take(100).Select(x => new FieldDeliveryRow(x.Id, x.DeliveryStatus ?? "Pending", x.Attempts, x.CreatedAtUtc)).ToListAsync(ct);
    }

    public async Task RetryFieldDeliveryAsync(Guid eventId, CancellationToken ct = default)
    {
        var id = await AdminAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var changed = await db.OperationEvents.Where(x => x.TenantId == id && x.Id == eventId && x.ProcessedAtUtc == null &&
            (x.Kind == OperationEventKind.FieldTaskAssigned || x.Kind == OperationEventKind.FieldTaskReviewed || x.Kind == OperationEventKind.FieldTaskReminder) &&
            (x.DeliveryStatus == "Failed" || x.DeliveryStatus == "Unknown")).ExecuteUpdateAsync(s =>
                s.SetProperty(x => x.DeliveryStatus, (string?)null).SetProperty(x => x.NextAttemptUtc, (DateTime?)null).SetProperty(x => x.Attempts, 0), ct);
        if (changed == 0) throw new InvalidOperationException("Tekrar denemeye uygun kayıt yok.");
        AuditHelper.Append(db, tenant, user, $"Telegram bildirim tekrarı istendi ({eventId})", "Telegram"); await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
    }

    public async Task DispatchFieldEventsAsync(FieldStaffService staff, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var enabled = await db.TelegramSettings.AsNoTracking().Where(x => x.Enabled && x.FieldNotificationsSinceUtc != null &&
            db.Tenants.Any(t => t.Id == x.TenantId && t.Status == TenantStatus.Active)).ToListAsync(ct);
        foreach (var config in enabled)
        {
            var queue = db.OperationEvents.Where(x => x.TenantId == config.TenantId && x.ProcessedAtUtc == null &&
                x.CreatedAtUtc >= config.FieldNotificationsSinceUtc && (x.Kind == OperationEventKind.FieldTaskAssigned || x.Kind == OperationEventKind.FieldTaskReviewed || x.Kind == OperationEventKind.FieldTaskReminder));
            await queue.Where(x => x.DeliveryStatus == "Sending" && x.NextAttemptUtc < now)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.DeliveryStatus, "Unknown"), ct);
            var batch = await queue.AsNoTracking().Where(x => x.DeliveryStatus == null && (x.NextAttemptUtc == null || x.NextAttemptUtc <= now))
                .OrderBy(x => x.CreatedAtUtc).Take(20).ToListAsync(ct);
            foreach (var item in batch)
            {
                var job = queue.Where(x => x.Id == item.Id);
                if (await job.Where(x => x.DeliveryStatus == null).ExecuteUpdateAsync(s => s.SetProperty(x => x.DeliveryStatus, "Sending")
                    .SetProperty(x => x.NextAttemptUtc, now.AddMinutes(10)).SetProperty(x => x.Attempts, x => x.Attempts + 1), ct) == 0) continue;
                var recipient = await (from task in db.Set<OperationFieldTask>() join g in db.Set<FieldStaffGrant>()
                    on new { task.TenantId, Id = task.GrantId } equals new { g.TenantId, Id = (Guid?)g.Id }
                    where task.TenantId == config.TenantId && task.Id == item.AggregateId && task.Revision == item.Revision &&
                        g.VerifiedAtUtc != null && g.RevokedAtUtc == null select new { g.Id, g.ExpectedTelegramId, g.Locale }).SingleOrDefaultAsync(ct);
                if (recipient == null || !await staff.ActiveMemberships(config.TenantId, recipient.ExpectedTelegramId).AnyAsync(g => g.Id == recipient.Id, ct))
                {
                    await job.ExecuteUpdateAsync(s => s.SetProperty(x => x.DeliveryStatus, "Superseded").SetProperty(x => x.ProcessedAtUtc, now), ct);
                    continue;
                }
                var attempt = new FieldDeliveryAttempt { TenantId=config.TenantId, EventId=item.Id, Code=$"DA-{Guid.NewGuid():N}", State="Sending" };
                db.Add(attempt); await db.SaveChangesAsync(ct);
                try
                {
                    var body = await db.Set<TelegramFieldTemplate>().AsNoTracking().Where(x=>x.TenantId==config.TenantId && x.Kind==item.Kind &&
                        x.Locale==recipient.Locale && x.Active).Select(x=>x.Body).SingleOrDefaultAsync(ct)
                        ?? (recipient.Locale=="en"?"Your field task has been updated. Open the association Mini App for details.":"Saha göreviniz güncellendi. Ayrıntılar için derneğin Mini App menüsünü açın.");
                    var result = await CallAsync(_protector.Unprotect(config.ProtectedBotToken), "sendMessage", new { chat_id = recipient.ExpectedTelegramId,
                        text = body }, ct);
                    attempt.State="Sent";
                    var msgId = result.GetProperty("message_id").GetInt64();
                    await job.ExecuteUpdateAsync(s => s.SetProperty(x => x.DeliveryStatus, "Sent").SetProperty(x => x.ProviderMessageId, msgId)
                        .SetProperty(x => x.ProcessedAtUtc, DateTime.UtcNow), ct);
                }
                catch (InvalidOperationException ex) when (ex.Message.StartsWith("Telegram isteği kabul edilmedi", StringComparison.Ordinal))
                {
                    attempt.State="Rejected";
                    await job.ExecuteUpdateAsync(s => s.SetProperty(x => x.DeliveryStatus, item.Attempts >= 3 ? "Failed" : null)
                        .SetProperty(x => x.NextAttemptUtc, now.AddMinutes(1 << item.Attempts)), ct);
                }
                catch (Exception) when (!ct.IsCancellationRequested)
                {
                    attempt.State="Unknown";
                    await job.ExecuteUpdateAsync(s => s.SetProperty(x => x.DeliveryStatus, "Unknown"), ct);
                }
                attempt.FinishedAtUtc=DateTime.UtcNow;await db.SaveChangesAsync(ct);
            }
        }
    }
}
