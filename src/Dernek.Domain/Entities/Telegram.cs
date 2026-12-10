namespace Dernek.Domain.Entities;

public sealed class TelegramSettings : TenantEntity
{
    public string ProtectedBotToken { get; set; } = "";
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
