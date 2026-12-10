namespace Dernek.Common.Logic;

public sealed record SettingsItem(string Id, string Title, string Description, string Icon, string Tone, string Group);

/// <summary>Dernek ayarlarının navigasyonu, menüsü ve eski modül adresleri için tek kaynak.</summary>
public static class SettingsCatalog
{
    public static readonly IReadOnlyList<(string Id, string Title)> Groups =
    [("general", "Genel"), ("digital", "Dijital Hizmetler")];

    public static readonly IReadOnlyList<SettingsItem> Items =
    [
        new("appearance", "Görünüm", "Tema ve yazı boyutu", "palette", "purple", "general"),
        new("currency", "Para Birimi", "Rapor ve tutar gösterimleri", "currency_exchange", "green", "general"),
        new("organization", "Dernek Bilgileri", "Çalışma alanı ve dernek kimliği", "account_balance", "slate", "general"),
        new("social-profiles", "Web & Sosyal Medya Profilleri", "Web sitesi, sosyal ağlar ve WhatsApp iletişim bilgileri", "share", "teal", "digital"),
        new("website", "Web Sitesi ve SEO", "Arama görünürlüğü ve web performansı", "language", "blue", "digital"),
        new("mobile", "Mobil Uygulama", "iOS ve Android kanal yönetimi", "smartphone", "purple", "digital"),
        new("member-portal", "Bağış & Aidat Portalı", "Üye portalı ve dijital hizmetler", "lock_person", "teal", "digital"),
        new("payments", "Online Bağış & Ödeme", "Ödeme kanalının durumu ve bağış işlemleri", "credit_card", "green", "digital"),
        new("telegram", "Telegram", "Bot, Mini App ve CRM video alımı", "send", "blue", "digital"),
        new("content", "İçerik Yönetimi", "Haber, duyuru ve faaliyet raporları", "article", "orange", "digital")
    ];

    public static SettingsItem? Find(string? id) => Items.FirstOrDefault(i => i.Id == id);

    public static string? FromLegacyModule(string slug) => slug switch
    {
        "settings" or "web-mobile" => "",
        "web-seo" => "website",
        "custom-mobile" => "mobile",
        "donation-portal" => "member-portal",
        "online-donations" => "payments",
        "content-management" => "content",
        _ => null
    };
}
