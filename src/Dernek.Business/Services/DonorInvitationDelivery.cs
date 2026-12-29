using System.Net;
using System.Net.Http.Headers;
using System.Net.Mail;
using System.Security.Cryptography;
using System.Text;
using Dernek.Common.Enums;
using Dernek.Data.Persistence;
using Dernek.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace Dernek.Business.Services;

public sealed class DonorInvitationDelivery(DernekDbContext db, DonorRelationshipService relationships, IConfiguration configuration)
{
    private static readonly HttpClient Sms = new(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(20) };

    private IConfigurationSection Settings(Guid tenantId, DonorAccessChannel channel) =>
        configuration.GetSection($"DonorDelivery:{tenantId}:{channel}");

    private bool Configured(Guid tenantId, DonorAccessChannel channel)
    {
        var values = Settings(tenantId, channel);
        if (channel == DonorAccessChannel.Email)
        {
            var port = values["Port"];
            return !string.IsNullOrWhiteSpace(values["Host"]) && MailAddress.TryCreate(values["From"], out _) &&
                (port == null || (int.TryParse(port, out var n) && n is >= 1 and <= 65535)) &&
                string.IsNullOrWhiteSpace(values["Username"]) == string.IsNullOrWhiteSpace(values["Password"]);
        }
        return channel == DonorAccessChannel.Sms && values["AccountSid"] is { Length: 34 } sid &&
            sid.StartsWith("AC", StringComparison.Ordinal) && sid.Skip(2).All(Uri.IsHexDigit)
            && !string.IsNullOrWhiteSpace(values["Token"]) && !string.IsNullOrWhiteSpace(values["From"]);
    }

    public Task QueueAsync(Guid donorId, Guid requestId, Guid revision, CancellationToken ct = default) =>
        CommandTransaction.RunAsync(db, requestId, async () =>
    {
        var (tenantId, actor, donor) = await relationships.ScopeAsync(donorId, ct);
        var row = await db.DonorAccessRequests.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenantId && x.DonorId == donorId && x.Id == requestId, ct)
            ?? throw new KeyNotFoundException();
        if (row.Status != DonorAccessRequestStatus.Prepared || donor.Revision != row.ContactRevision || row.Revision != revision || row.RedeemedAtUtc != null)
            throw new InvalidOperationException("Güncel ve belgeli bir erişim talebi gereklidir.");
        if (!Configured(tenantId, row.Channel)) throw new InvalidOperationException("Bu dernek için gönderim sağlayıcısı yapılandırılmamış.");
        if (!(row.Channel == DonorAccessChannel.Email ? donor.EmailCommunicationConsent : donor.SmsCommunicationConsent))
            throw new InvalidOperationException("Seçilen kanal için iletişim izni gereklidir.");
        var prior = await db.OperationEvents.AnyAsync(x => x.TenantId == tenantId && x.AggregateId == requestId && x.Revision == revision
            && x.Kind == OperationEventKind.DonorInvitationQueued, ct);
        if (prior) return requestId;
        OperationOutbox.Append(db, tenantId, actor, requestId, revision, OperationEventKind.DonorInvitationQueued);
        db.AuditLogs.Add(new AuditLogEntry { Code = $"AUD-{Guid.NewGuid():N}", TenantId = tenantId, ActorUserId = actor,
            ModuleLabel = "Bağışçılar", Action = $"Erişim daveti gönderim kuyruğuna alındı ({requestId})" });
        await db.SaveChangesAsync(ct);
        return requestId;
    }, ct);

    public async Task DispatchAsync(CancellationToken ct)
    {
        var events = db.OperationEvents.Where(x => x.Kind == OperationEventKind.DonorInvitationQueued && x.ProcessedAtUtc == null);
        await events.Where(x => x.DeliveryStatus == "Sending" && x.NextAttemptUtc < DateTime.UtcNow)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.DeliveryStatus, "Unknown"), ct);
        var batch = await events.AsNoTracking().Where(x => x.DeliveryStatus == null).OrderBy(x => x.CreatedAtUtc).Take(20).ToListAsync(ct);
        foreach (var item in batch)
        {
            var job = events.Where(x => x.TenantId == item.TenantId && x.Id == item.Id);
            if (await job.Where(x => x.DeliveryStatus == null).ExecuteUpdateAsync(s => s.SetProperty(x => x.DeliveryStatus, "Sending")
                .SetProperty(x => x.NextAttemptUtc, DateTime.UtcNow.AddMinutes(3)).SetProperty(x => x.Attempts, x => x.Attempts + 1), ct) == 0) continue;
            var row = await db.DonorAccessRequests.AsNoTracking().Where(x => x.TenantId == item.TenantId && x.Id == item.AggregateId && x.Revision == item.Revision
                && x.Status == DonorAccessRequestStatus.Prepared && x.ContactRevision == x.Donor.Revision && x.RedeemedAtUtc == null &&
                (x.Channel == DonorAccessChannel.Email ? x.Donor.EmailCommunicationConsent : x.Donor.SmsCommunicationConsent))
                .Select(x => new { x.Channel, Recipient = x.Channel == DonorAccessChannel.Email ? x.Donor.ContactEmail : x.Donor.ContactPhone }).SingleOrDefaultAsync(ct);
            var slug = await db.Tenants.Where(t => t.Id == item.TenantId && t.Status == TenantStatus.Active).Select(t => t.Slug).SingleOrDefaultAsync(ct);
            var state = "Suppressed";
            if (row != null && !string.IsNullOrWhiteSpace(row.Recipient) && slug != null && Configured(item.TenantId, row.Channel))
            {
                var value = Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
                var hash = DonorActivityService.Hash(value);
                var updated = await db.DonorAccessRequests.Where(x => x.TenantId == item.TenantId && x.Id == item.AggregateId && x.Revision == item.Revision
                    && x.Status == DonorAccessRequestStatus.Prepared && x.ContactRevision == x.Donor.Revision && x.RedeemedAtUtc == null &&
                    db.Tenants.Any(t => t.Id == item.TenantId && t.Status == TenantStatus.Active) &&
                    (x.Channel == DonorAccessChannel.Email ? x.Donor.EmailCommunicationConsent && x.Donor.ContactEmail == row.Recipient
                        : x.Donor.SmsCommunicationConsent && x.Donor.ContactPhone == row.Recipient))
                    .ExecuteUpdateAsync(s => s.SetProperty(x => x.InvitationHash, hash).SetProperty(x => x.InvitationExpiresUtc, DateTime.UtcNow.AddHours(1))
                        .SetProperty(x => x.Revision, Guid.NewGuid()), ct);
                if (updated == 1)
                {
                    var body = $"Dernek üye portalında Bağışlarım bölümünü açın. Dernek: {slug}. Bir saat geçerli erişim kodunuz: {value}";
                    try { state = await SendAsync(Settings(item.TenantId, row.Channel), row.Channel, row.Recipient, body, ct); }
                    catch (Exception) when (!ct.IsCancellationRequested) { state = "Unknown"; }
                }
            }
            await job.ExecuteUpdateAsync(s => s.SetProperty(x => x.DeliveryStatus, state).SetProperty(x => x.ProcessedAtUtc, DateTime.UtcNow), ct);
        }
    }

    private static async Task<string> SendAsync(IConfigurationSection settings, DonorAccessChannel channel, string recipient, string body, CancellationToken ct)
    {
        if (channel == DonorAccessChannel.Email)
        {
            using var client = new SmtpClient(settings["Host"]!, settings.GetValue("Port", 587)) { EnableSsl = true };
            if (!string.IsNullOrWhiteSpace(settings["Username"])) client.Credentials = new NetworkCredential(settings["Username"], settings["Password"]);
            using var mail = new MailMessage(settings["From"]!, recipient, "Dernek bağışçı erişim kodu", body);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(20));
            await client.SendMailAsync(mail, timeout.Token);
            return "Accepted";
        }
        var sid = settings["AccountSid"]!;
        using var request = new HttpRequestMessage(HttpMethod.Post, $"https://api.twilio.com/2010-04-01/Accounts/{sid}/Messages.json");
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.ASCII.GetBytes($"{sid}:{settings["Token"]}")));
        request.Content = new FormUrlEncodedContent(new Dictionary<string, string> { ["From"] = settings["From"]!, ["To"] = recipient, ["Body"] = body });
        using var response = await Sms.SendAsync(request, ct);
        return response.StatusCode == HttpStatusCode.Created ? "Accepted" : (int)response.StatusCode is >= 400 and < 500 ? "Rejected" : "Unknown";
    }
}
