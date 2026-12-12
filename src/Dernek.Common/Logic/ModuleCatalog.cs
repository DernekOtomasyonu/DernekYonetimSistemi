namespace Dernek.Common.Logic;

/// <summary>sample/src/data/modulesNav.ts portu. Sidebar, TopBar, Landing modulleri buradan beslenir (tek kaynak).</summary>
public sealed record ModuleCatalogItem(string Id, string Label, string Group, string ShortDesc, string Icon);

public static class ModuleCatalog
{
    public static readonly IReadOnlyList<(string Id, string Label)> Groups =
    [
        ("general", "Genel Merkez"),
        ("member-operations", "Üye & Şube"),
        ("aid-donations", "Kurban, Bağış & Yardım"),
        ("enterprise", "Kurumsal"),
        ("settings", "Yönetim"),
    ];

    public static readonly IReadOnlyList<ModuleCatalogItem> Modules =
    [
        new("overview", "Genel Bakış", "general", "Tüm dernek operasyonları, fon havuzu ve hızlı işlem merkezi", "dashboard"),
        new("members-dues", "Üye & Aidat Yönetimi", "member-operations", "Üye sicili, dijital QR kartlar, oy hakkı ve yıllık aidat takibi", "group"),
        new("membership-lifecycle", "Üyelik Başvuruları", "member-operations", "Başvuru, karar ve bildirim süreçleri", "assignment"),
        new("members-donors", "Üye & Bağışçı Yönetimi", "member-operations", "Bireysel, kurumsal ve uluslararası destekçi yaşam boyu değeri", "volunteer_activism"),
        new("branches", "Şube & Temsilcilikler", "member-operations", "Genel merkez, yurt içi şubeler ve uluslararası ülke ofisleri", "account_balance"),
        new("dues-cashflow", "Aidat & Nakit Akışı", "member-operations", "Çoklu döviz nakit giriş-çıkış defteri ve tahsilat akışı", "account_balance_wallet"),
        new("projects-events", "Proje & Etkinlik Yönetimi", "member-operations", "Ülke/bölge projeleri, sabit/esnek fonlama ve Genel Kurul takibi", "event"),
        new("sacrifice-management", "Kurban Organizasyonu", "aid-donations", "Bayram/Yıl içi kurban dönemleri, Vacip/Adak/Akika ve video/görsel gönderimi", "workspaces"),
        new("social-aid", "Sosyal Yardımlar & Takip", "aid-donations", "Yapılan sosyal yardımların ülke/bölge bazlı teslimat ve makbuz takibi", "handshake"),
        new("donations", "Bağış Yönetimi", "aid-donations", "Şartlı/şartsız bağış kayıtları, dijital makbuz ve mutabakat", "receipt_long"),
        new("cash-aid", "Nakdi Yardımlar", "aid-donations", "İhtiyaç sahibi hane incelemeleri, burs ve acil nakdi destek onayları", "payments"),
        new("in-kind-aid", "Ayni Yardımlar", "aid-donations", "Depo, lot/SKT takibi, gıda kolisi ve lojistik stok sevkiyatı", "inventory_2"),
        new("sustainable-aid", "Sürdürülebilir Yardımlar", "aid-donations", "Mikro kredi, yetim sponsorluğu ve kalıcı altyapı programları", "eco"),
        new("campaigns-funding", "Kampanya ve Kitlesel Fonlama", "aid-donations", "Sabit & esnek bağış seçenekli kitlesel fonlama kampanyaları", "campaign"),
        new("accounting-periods", "Hesap Planı ve Dönemler", "enterprise", "Hesap eşlemeleri ve mali dönem kapanışları", "calculate"),
        new("bank-reconciliation", "Banka Mutabakatı", "enterprise", "Ekstre içe aktarma ve ödeme eşleştirme", "account_balance"),
        new("accounting", "Muhasebe Yönetimi", "enterprise", "Dahili muhasebe kayıtları ve fon takibi", "calculate"),
        new("telegram-videos", "Telegram Videoları", "enterprise", "Mini App video gelen kutusu ve CRM bağlantısı", "video_library"),
        new("crm", "Müşteri İlişkileri (CRM)", "enterprise", "Kurumsal sponsorluk, hibe ortaklıkları ve protokol hunisi", "hub"),
        new("human-resources", "Dernek Ekibi & İnsan Kaynakları", "enterprise", "Yönetim kurulu, ekipler, personel ve gönüllü sicili", "groups"),
        new("integrations", "Entegrasyonlar", "enterprise", "Sanal POS, TCMB, DERBİS, WhatsApp Business ve banka bağlantıları", "extension"),
        new("productivity", "Verimlilik Araçları", "enterprise", "Onay iş akışları, görev listeleri ve yasal takvim hatırlatıcıları", "checklist"),
        new("governance", "Kurumsal Yönetim", "enterprise", "Genel kurul, toplantı ve karar kayıtları", "groups"),
        new("official-registers", "Defter ve Tasdik Arşivi", "enterprise", "Tasdik ve sıralı kayıt belgeleri", "menu_book"),
        new("official-receipts", "Alındı Belgeleri", "enterprise", "Harici belge ve tahsilat yetkisi kayıtları", "receipt_long"),
        new("document-archive", "Belge Arşivi", "enterprise", "Kanıt belgeleri ve bütünlük kayıtları", "folder"),
        new("regulatory-forms", "Beyanname ve Bildirim", "enterprise", "Beyanname hazırlığı ve harici bildirim kanıtı", "description"),
        new("compliance", "Mevzuat ve Resmî Kayıtlar", "enterprise", "Belge ve bildirim takibi", "description"),
        new("internal-audit", "İç Denetim", "enterprise", "Bulgu ve kanıt takibi", "fact_check"),
        new("access-management", "Yetki ve Denetim", "settings", "Yönetici yetki profilleri ve denetim geçmişi", "admin_panel_settings"),
        new("privacy-requests", "İlgili Kişi Başvuruları", "settings", "Cevap süresi ve kanıt takibi", "assignment"),
        new("privacy-retention", "Saklama ve İmha", "settings", "Saklama kuralları ve onaylı imha işlemleri", "policy"),
        new("privacy", "KVKK Yönetimi", "settings", "Ayrı metin sürümleri ve işlem geçmişi", "policy"),
        new("settings", "Ayarlar", "settings", "Görünüm, dernek bilgileri, dijital kanallar ve ödeme tercihleri", "settings"),
    ];

    public static ModuleCatalogItem ById(string id) => Modules.FirstOrDefault(m => m.Id == id) ?? Modules[0];
}
