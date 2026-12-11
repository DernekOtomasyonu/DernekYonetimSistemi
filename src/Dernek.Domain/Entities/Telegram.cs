namespace Dernek.Domain.Entities;

public sealed class TelegramSettings : TenantEntity
{
    public string ProtectedBotToken { get; set; } = "";
    public string? WebhookSecretHash { get; set; }
    public DateTime? FieldNotificationsSinceUtc { get; set; }
    public long BotId { get; set; }
    public string BotUsername { get; set; } = "";
    public string MiniAppUrl { get; set; } = "";
    public string MenuText { get; set; } = "Video Gönder";
    public bool Enabled { get; set; }
    public DateTime? VerifiedAtUtc { get; set; }
    public DateTime? MenuConfiguredAtUtc { get; set; }
}
public enum TelegramVideoStatus
{
    /// <summary>İnceleme bekliyor.</summary>
    PendingReview,
    /// <summary>İncelendi.</summary>
    Reviewed,
    /// <summary>Reddedildi.</summary>
    Rejected
}
public sealed class TelegramVideo : TenantEntity
{
    public Guid CrmContactId { get; set; }
    public long TelegramUserId { get; set; }
    public string SenderName { get; set; } = "";
    public string? SenderUsername { get; set; }
    public string FileName { get; set; } = "";
    public string ContentType { get; set; } = "";
    public byte[] Content { get; set; } = [];
    public long Size { get; set; }
    public string Sha256 { get; set; } = "";
    public string Description { get; set; } = "";
    public TelegramVideoStatus Status { get; set; }
    public DateTime? ReviewedAtUtc { get; set; }
    public Guid? ReviewedByUserId { get; set; }
}

public sealed class TelegramFieldUpdate : TenantEntity
{
    public long BotId { get; set; }
    public long UpdateNumber { get; set; }
    public Guid StaffId { get; set; }
    public string Kind { get; set; } = "";
    public string? ProtectedFileReference { get; set; }
}

public sealed class TelegramFieldTemplate : TenantEntity
{
    public OperationEventKind Kind { get; set; }
    public string Locale { get; set; } = "tr";
    public int Version { get; set; }
    public string Body { get; set; } = "";
    public Guid CreatedBy { get; set; }
    public Guid? ApprovedBy { get; set; }
    public DateTime? ApprovedAtUtc { get; set; }
    public bool Active { get; set; }
    public Guid Revision { get; set; } = Guid.NewGuid();
}

public sealed class FieldDeliveryAttempt : TenantEntity
{
    public Guid EventId { get; set; }
    public string State { get; set; } = "";
    public DateTime? FinishedAtUtc { get; set; }
}
