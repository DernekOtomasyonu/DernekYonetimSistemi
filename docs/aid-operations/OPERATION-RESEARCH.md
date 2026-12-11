# Kurban ve su kuyusu organizasyonları — saha uygulamaları araştırması

**Kapsam:** Mevcut Dernek Otomasyonu modüllerinin genişletilmesi; ayrı ürün veya portal değil. Bu doküman kaynak araştırması, idari süreç ve veri tasarımıdır, fiziki saha uygulama talimatı veya dinî/hukuki uygunluk belgesi değildir. İncelenme: 2026-12-11.

## 1. Kurumların yayımladığı uygulamalar

| Kurum ve kaynak | Yayımlanan uygulama | ERP açısından sonuç |
|---|---|---|
| [Diyanet Din İşleri Yüksek Kurulu açıklaması](https://www.diyanet.gov.tr/icerik/44984) | Vekâlet koşulları, kişi adına kayıt, hisse sahipliği, tür bazında ortaklık sınırları ve yetki kapsamı. | Ödeyen ile adına kayıt yapılan kişi ayrılır; her kayıt için yetkili tarafından doğrulanan vekâlet ve kural sürümü saklanır. |
| [Türkiye Diyanet Vakfı kurban bilgi sayfası](https://tdv.org/tr-TR/faaliyetlerimiz/kurban/) | Çok sayıda ülke ve bölge, farklı bağış kanalları; videolar düzenlenip bağışçılara ulaştırılıyor. | Dönem/bölge yönetimi, çoklu ödeme kanalı, yayın onayı ve bağışçı erişimi. |
| [TDV yıl içi yurt dışı bağışı](https://bagis.tdv.org/kurban/vekaleten-kurban-yurt-disi-15) | Adak, akika, şükür, nafile niyetleri; ilgili kişinin bilgileri ayrı alınır; açıklama alanı bu bilgilerin yerine geçmez; ülke/tür seçimi organizasyon politikasına bağlı. | Yapılandırılmış adına kayıt ve niyet alanları; opsiyonel ülke tercihi; tahmini teslim süresi ile gerçekleşen tarih ayrı. |
| [Türk Kızılay SSS](https://www.kizilay.org.tr/SSS?id=5) | Vekâlet kaydı, ülke planı kurum tarafından belirlenebilir; bağımsız denetim, görsel kayıt ve bildirim. | Yetkili onay/kanıt geçmişi, ülke tercih politikası, bildirim teslim durumu. |
| [Cansuyu su kuyusu](https://cansuyu.org.tr/tr/Su-Kuyusu) | Tam kuyu, hisseli kuyu ve serbest tutarlı havuz farklı seçenekler; isimlendirme ve video erişimi politikaya bağlı, bakım takibi yapılır. | Finans modeli, tabela tercihi, proje-katkı ilişkisi, özel bağışçı erişimi ve bakım kaydı. |
| [İHH fotoğraf SSS](https://ihh.org.tr/sss/acilan-su-kuyusunun-fotografini-alabilir-miyim) | Tamamlanan kuyu fotoğrafı bağışçıya iletiliyor. | Medya teslimi proje kaydının bir aşaması. |
| [İHH Nederland su projeleri](https://ihhnl.org/tr/project/su-projeleri/) | Yerel ortaklarla toplu projeler; izin, kontrol, konum, derinlik, yararlanıcı sayısı, rapor ve bakım. Ülke/model/yer maliyetleri farklı. | Yerel partner, saha projesi, bütçe, aşama/kanıt, bakım ve rapor modeli. |
| [Tebessüm hisseli su kuyusu](https://tebessum.org.tr/bagis/hisseli-su-kuyusu) | Birden fazla hisse alınabilir; belirli isimlendirme koşulları ve proje görsel kayıtları. | Sipariş kalemi/hisse kimliği, tabela tercihi, bir medya kaydının farklı katkılara yetkili erişimi. |
| [Telegram Mini Apps](https://core.telegram.org/bots/webapps) | Sunucu tarafında initData doğrulaması ve istemci özellikleri. | Mevcut Telegram kimliğini yetkili personel ve görev kapsamında doğrula; kullanıcıdan gelen ID/QR tek başına yetki değildir. |

Kurumlar kendi iç gruplandırma yazılımlarını veya algoritmalarını kamuya açık sayfalarında paylaşmıyor. Aşağıdaki ERP kuralları ilgili yayımlanmış uygulamalardan çıkarılan tasarım önerileridir; kurumların iç sistemlerinin birebir kopyası değildir. Yayımlanan fiyatlar dönem ve ülkeye göre değişir, 2027 için sabit fiyat kabul edilmez.

## 2. Kişiler ve kayıtlar

- Donor: ödeyen gerçek veya tüzel kişi; ERP sicili.
- Order: ödeme niyeti; bağışçı, kampanya, para birimi, benzersiz referans.
- OrderLine: ürün, fiyat sürümü, miktar ve snapshot.
- ShareDesignation: her bağımsız kurban payının adına kayıt yapılan kişi, niyet, yetki kapsamı ve durum; sahiplik/vekâlet doğrulaması yetkili dernek sorumlusu tarafından belgelenir. Ödeyen, adına kayıt yapılan kişi ve sosyal yardım yararlanıcısı birbirinden ayrı kavramlar. Serbest açıklama alanından isim tahmini yapılmaz.
- WaterContribution: tam proje, sabit sponsorluk payı veya esnek havuz katkısı; ayrı isim/tabela izni, proje tahsisi ve finans durumu.
- Operation: idari plan/gerçekleşme kaydı; onay, yetkili doğrulaması, istisna ve denetim izleri.
- Evidence: tek dosya, yetkili ilişkilendirme ve yayın incelemesi; bağışçının kendi kaydı dışındaki PII erişilebilir değil.

## 3. Mevcut ERP karşılıkları ve boşluk

| Bileşen | Mevcut | Tamamlanacak |
|---|---|---|
| Campaign / CampaignOperation | kampanya taslak, onay, kapanış | dönem, fiyat/ürün kataloğu, açık alım koşulları |
| Donor / Donation / FinanceService | sicil, kayıt, mutabakat, finans | ödeme ve kişi adına kayıt ayrımı, bağımsız katkı kimlikleri, iade/istisna |
| QurbaniRecord | bir bağışçı ve toplu hisse adedi | pay ayrıştırması, güvenli tarihçe ve yetkili organizasyon kayıtları |
| ProjectEvent / SustainableProgram | proje, genel bütçe, destek ve program | tam kuyu, sabit sponsorluk payı, havuz, aşama/izin/kanıt/teslimat |
| HrStaff / OrganizationTeam | ekip/personel sicilleri | görev kapsamı ve verified Telegram bağlantısı |
| TelegramVideo / TelegramService | doğrulanmış Mini App yükleme, CRM bağlantısı | göreve dayalı bağlam, yükleme onayı, medya-proje/bağış kaydı bağlantıları ve bağışçı yayını |
| QrCard | gerçek üye referans QR | bağımsız, opak operasyon/proje referans kodu ve barkod; yetki kontrolü |
| Üye portalı | kendi bağış/kurban kayıtları | doğrulanmış ilişkiye göre durum ve yayımlanmış medya |

## 4. Yönetim arayüzü

Mevcut Kurban, Kampanyalar, Bağışlar, Sürdürülebilir Yardımlar, Projeler, Dernek Ekibi, Takvim/Görevler, Telegram Videoları ve Üye Portalı ekranları kullanılır. Kurban yönetimi: dönem ve kayıt listesi, bağış/vekâlet kontrolü, yetkili plan incelemesi, kayıt durumu, kanıtlar ve bildirim geçmişi. Su kuyusu yönetimi: proje fonlama tipi, bütçe, katkılar, onaylı aşamalar, yerel partner, kanıt ve bakım. Toplu işlemler geri alınabilir taslak ile başlar; kesinleştirme ayrı yönetici onayı gerektirir. Yasal/dinî ve yerel hayvan refahı uygunluğu, yetkili insanlar tarafından doğrulanır; yazılım fiziksel işlemleri veya kararları üstlenmez.

## 5. Fiyat ve muhasebe

Dernek + dönem + ülke/bölge + ürün + para birimi + geçerlilik aralığı + sürüm. Aktif tutar ERP yöneticisinin onayladığı fiyat; tarihsel örnekler otomatik kopyalanmaz. Sipariş tutarı ve para birimi değişmez; ödeme teyidi mevcut Donation/Cashflow kayıtlarından gelir. Su projesinin fonlanan tutarı mutabakatlı katkıların toplamı, bekleyen ödeme ayrı. Kuyu finansman modeli ve tabela koşulu kampanya politikasınca belirlenir; sabit pay ve serbest bağış farklılaştırılır. İade silme değil ters kayıt, düzeltme geçmişi.

## 6. Telegram ve kanıt güvenliği

Mevcut Mini App video giriş formu tek başına işlem bağlamını kanıtlamaz. Telegram kimliğinin sunucudaki doğrulanması yanında personel/tenant ve atanmış görev kontrolü zorunlu. Referans QR/barkod kimlik belgesi veya erişim anahtarı değildir; sadece kayıt bulmaya yarar. Dosya hash, boyut/tür, yükleme durumu, mükerrer işlem, yetkili inceleme ve yayın durumu ayrı tutulur. İnternet kesilirse bekleyen kayıt gösterilir; sunucu onayı yokken teslim edilmiş sayılmaz. İşlem videoları herkese açık paylaşılmaz; ilgili kaydın sahibi için yetkili erişim, üçüncü kişilerin mahremiyeti korunur. Bildirim başarısızsa tekrar deneme ve yönetici uyarısı, gönderildi bilgisi yalnız gerçek teslimat durumundan türetilir.

## 7. Kabul kontrol listesi

- Aynı ödeme ikinci kez kaydedilemez, iki aynı isim otomatik birleştirilemez.
- Bağışçı ve adına kayıt yapılan kişi farkı raporlanır; yanlış veya belirsiz kimlik manuel incelemeye düşer.
- Aktif fiyat güncellemesi geçmiş siparişleri etkilemez; döviz, kısmi ödeme ve iade ayrı durumlar.
- Onay/mutabakat eksik kayıtlar uygun olarak işaretlenmez; taslak değişikliği geçmişi ve ayrı onay mevcut.
- Aynı QR veya barkod başka tenant kapsamından çözümlenemez; tarama kimlik doğrulamanın yerine geçmez.
- Aynı medya dosyası bir kere kaydedilebilir, yetkili birden fazla kayıtla ilişkilendirilebilir.
- Yetkisiz Mini App kullanıcısı dosya/işlem kaydına erişemez.
- Kuyu katkı toplamı, açık tutar, aşama geçmişi ve teslimat belgeleri tutarlı.
- 5.000 kayıtlık yükte toplu finansal ve idari kayıt sorguları, filtreleme, tekrar işlem ve denetim geçmişi test edilir.
- Mevcut ERP finans, CRM ve portal ile çift kayıt oluşmaz.

## 8. Sonraki geliştirme

Mevcut planın faz sırası korunur: kampanya/sezon ve ürün tanımının tamamlanması, bağışçı ve tahsilat, vekâlet ve kişi adına kayıt, fiyat, yetkili operasyon kayıtları, QR, saha personeli/görev, Telegram ve medya, bağışçı portalı, su kuyusu, raporlama. Bu araştırma uygulama kodu veya canlı işlem oluşturmaz. Kaynaklardan alınan iş kuralları pilot dernek yetkililerince doğrulanmadan aktif edilmez.
