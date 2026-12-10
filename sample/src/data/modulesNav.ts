import { NavModuleItem } from '../types/erp';

export const MODULE_GROUPS: { id: NavModuleItem['group']; label: string }[] = [
  { id: 'genel', label: 'Genel Merkez' },
  { id: 'uye-operasyon', label: 'Üye & Şube' },
  { id: 'bagis-yardim', label: 'Kurban, Bağış & Yardım' },
  { id: 'dijital', label: 'Web Sitesi & Mobil' },
  { id: 'kurumsal', label: 'Kurumsal & Ayarlar' },
];

export const NAV_MODULES: NavModuleItem[] = [
  {
    id: 'overview',
    label: 'Genel Bakış',
    group: 'genel',
    shortDesc: 'Tüm dernek operasyonları, fon havuzu ve hızlı işlem merkezi',
  },
  // Üye & Operasyon
  {
    id: 'uye-aidat',
    label: 'Üye & Aidat Yönetimi',
    group: 'uye-operasyon',
    shortDesc: 'Üye sicili, dijital QR kartlar, oy hakkı ve yıllık aidat takibi',
  },
  {
    id: 'uye-bagisci',
    label: 'Üye & Bağışçı Yönetimi',
    group: 'uye-operasyon',
    shortDesc: 'Bireysel, kurumsal ve uluslararası destekçi yaşam boyu değeri',
  },
  {
    id: 'sube-temsilcilik',
    label: 'Şube & Temsilcilikler',
    group: 'uye-operasyon',
    shortDesc: 'Genel merkez, yurt içi şubeler ve uluslararası ülke ofisleri',
  },
  {
    id: 'aidat-nakit',
    label: 'Aidat & Nakit Akışı',
    group: 'uye-operasyon',
    shortDesc: 'Çoklu döviz nakit giriş-çıkış defteri ve tahsilat akışı',
  },
  {
    id: 'proje-etkinlik',
    label: 'Proje & Etkinlik Yönetimi',
    group: 'uye-operasyon',
    shortDesc: 'Ülke/bölge projeleri, sabit/esnek fonlama ve Genel Kurul takibi',
  },
  // Kurban, Bağış & Sosyal Yardım
  {
    id: 'kurban-organizasyonu',
    label: 'Kurban Organizasyonu',
    group: 'bagis-yardim',
    shortDesc: 'Bayram/Yıl içi kurban dönemleri, Vacip/Adak/Akika ve video/görsel gönderimi',
  },
  {
    id: 'bagis-yardim',
    label: 'Sosyal Yardımlar & Takip',
    group: 'bagis-yardim',
    shortDesc: 'Yapılan sosyal yardımların ülke/bölge bazlı teslimat ve makbuz takibi',
  },
  {
    id: 'bagis-yonetimi',
    label: 'Bağış Yönetimi',
    group: 'bagis-yardim',
    shortDesc: 'Şartlı/şartsız bağış kayıtları, dijital makbuz ve mutabakat',
  },
  {
    id: 'nakdi-yardim',
    label: 'Nakdi Yardımlar',
    group: 'bagis-yardim',
    shortDesc: 'İhtiyaç sahibi hane incelemeleri, burs ve acil nakdi destek onayları',
  },
  {
    id: 'ayni-yardim',
    label: 'Ayni Yardımlar',
    group: 'bagis-yardim',
    shortDesc: 'Depo, lot/SKT takibi, gıda kolisi ve lojistik stok sevkiyatı',
  },
  {
    id: 'surdurulebilir-yardim',
    label: 'Sürdürülebilir Yardımlar',
    group: 'bagis-yardim',
    shortDesc: 'Mikro kredi, yetim sponsorluğu ve kalıcı altyapı programları',
  },
  {
    id: 'kampanya-fonlama',
    label: 'Kampanya ve Kitlesel Fonlama',
    group: 'bagis-yardim',
    shortDesc: 'Sabit & esnek bağış seçenekli kitlesel fonlama kampanyaları',
  },
  // Web Sitesi & Mobil Uygulama
  {
    id: 'web-mobil',
    label: 'Web Sitesi & Mobil Uygulama',
    group: 'dijital',
    shortDesc: 'Dernek dijital kanalları, trafik ve dönüşüm performansı',
  },
  {
    id: 'online-bagis',
    label: 'Online Bağış & Ödeme',
    group: 'dijital',
    shortDesc: 'Canlı sanal POS ödeme akışı, düzenli talimat ve döviz desteği',
  },
  {
    id: 'icerik-yonetimi',
    label: 'İçerik Üretimi ve Yönetimi',
    group: 'dijital',
    shortDesc: 'Çok dilli haber, faaliyet raporu ve duyuru yayın stüdyosu',
  },
  {
    id: 'ozel-mobil',
    label: 'Özel Mobil Uygulama',
    group: 'dijital',
    shortDesc: 'iOS & Android üye, gönüllü ve çevrimdışı saha uygulaması kontrolü',
  },
  {
    id: 'bagis-portali',
    label: 'Bağış & Aidat Portalı',
    group: 'dijital',
    shortDesc: 'Self-servis üye/bağışçı paneli, makbuz ve KVKK tercihleri',
  },
  {
    id: 'web-seo',
    label: 'Dernek Web Sitesi ve SEO',
    group: 'dijital',
    shortDesc: 'Organik arama görünürlüğü, sayfa hızı ve yapısal veri yönetimi',
  },
  // Kurumsal Yönetim & Ayarlar
  {
    id: 'muhasebe',
    label: 'Muhasebe Yönetimi',
    group: 'kurumsal',
    shortDesc: 'Yevmiye defteri, kısıtlı/serbest fonlar ve 5253 DERBİS uyumu',
  },
  {
    id: 'crm',
    label: 'Müşteri İlişkileri (CRM)',
    group: 'kurumsal',
    shortDesc: 'Kurumsal sponsorluk, hibe ortaklıkları ve protokol hunisi',
  },
  {
    id: 'insan-kaynaklari',
    label: 'İnsan Kaynakları',
    group: 'kurumsal',
    shortDesc: 'Personel sicili, saha sözleşmeleri, izin bakiyesi ve bordro',
  },
  {
    id: 'entegrasyonlar',
    label: 'Entegrasyonlar',
    group: 'kurumsal',
    shortDesc: 'Sanal POS, TCMB, DERBİS, WhatsApp Business ve banka bağlantıları',
  },
  {
    id: 'verimlilik',
    label: 'Verimlilik Araçları',
    group: 'kurumsal',
    shortDesc: 'Onay iş akışları, görev listeleri ve yasal takvim hatırlatıcıları',
  },
  {
    id: 'ayarlar',
    label: 'Görünüm & Yazı Boyutu',
    group: 'kurumsal',
    shortDesc: 'En az 16px yazı boyutu, tema ve para birimi tercihleri',
  },
];
