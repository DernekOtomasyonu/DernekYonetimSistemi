namespace Dernek.Common.Logic;

public sealed record SettingsItem(string Id, string Title, string Description, string Icon, string Tone, string Group);

/// <summary>Dernek ayarlarının navigasyonu, menüsü ve eski modül adresleri için tek kaynak.</summary>
public static class SettingsCatalog
{
    public static readonly IReadOnlyList<(string Id, string Title)> Groups =
    [("general", "Genel"), ("digital", "Dijital Hizmetler")];

    public static readonly IReadOnlyList<SettingsItem> Items =
    [
        new("appearance", "Görünüm", "Tema, renk tonu ve yazı boyutu", "palette", "purple", "general"),
        new("currency", "Para Birimi", "Rapor ve tutar gösterimleri", "currency_exchange", "green", "general"),
        new("organization", "Dernek Bilgileri", "Kurum kimliği, adres, iletişim, web sitesi ve sosyal medya", "account_balance", "slate", "general"),
        new("print-templates", "Belge Şablonları", "Bağış ve tabloların yazdırma görünümü", "print", "blue", "general"),
        new("payments", "Bağış ve Ödeme Ayarları", "Hazır bağış tutarları ve ödeme bağlantıları", "credit_card", "green", "digital"),
        new("bank-accounts", "Bağış Banka Hesapları", "Banka hesabı ekleme ve bağışa açma", "account_balance", "blue", "digital"),
        new("donation-form", "Paylaşılabilir Bağış Formu", "Form bağlantısı, siteye ekleme kodu ve havale referansları", "volunteer_activism", "teal", "digital"),
        new("telegram", "Telegram", "Bot bağlantısı, saha bildirimleri ve şablonlar", "send", "blue", "digital")
    ];

    public static SettingsItem? Find(string? id)
    {
        var itemId = id == "social-profiles" ? "organization" : id;
        return Items.FirstOrDefault(item => item.Id == itemId);
    }

    public static string? FromLegacyModule(string slug) => slug switch
    {
        "settings" or "web-mobile" or "custom-mobile" => "",
        "web-seo" => "social-profiles",
        "donation-portal" or "online-donations" => "payments",
        _ => null
    };
}
