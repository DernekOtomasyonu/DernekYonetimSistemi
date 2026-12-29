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

## 3. İlk analizdeki ERP karşılıkları ve boşluklar

Bu tablo ilk tasarım tarihindeki durumu gösterir. Güncel uygulama karşılığı bölüm 9’da ve geliştirme planının faz teslimlerindedir.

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

## 9. Merkezden sahaya örnek iş günü ve uygulamadaki karşılığı

### Kim kiminle eşleştirilir?

Bir aile üyesi üç farklı kişi adına ödeme yaptığında bir bağışçı, bir sipariş ve üç ayrı hisse izlenir. Her hisse için adına işlem yapılan kişi ve vekâlet kapsamı kontrol edilir. Aynı ad ve soyadı taşıyan iki kişiyi birleştirmek ya da bütün hisseleri otomatik olarak ödeyenin adına yazmak yanlış teslimata yol açabilir. Dağıtımı alacak haneleri saha ortağı ihtiyaç tespitine göre belirler. Kurban hissesinin izlenebilirliği için her bağışçıya bir hane seçmek gerekmez. İHH, önce bölge raporu hazırlandığını, yerel ortakların ihtiyaç tespitine katıldığını ve görevli ekiplerin bölgeye vekâletlerle gittiğini anlatır. [İHH kurban organizasyonu](https://ihh.org.tr/sss/kurban)

Hayvanın hissedarları ile saha çalışma grubu farklı büyüklüklerde olabilir. TDV büyükbaş için bir ila yedi ortak bildirir. Onaylı kapasitesi yedi olan iki hayvanın aynı saha grubunda bulunması, **iki ayrı yedi paylık kayıt** oluşturur. Her videonun hangi hayvanın hangi hisselerini kapsadığı buradan bulunur. Derneğin yetkili inceleyicisi tür ve kapasite kuralını belgelendirir. Bayramın belirli dönemiyle yıl boyu alınan adak başvurularının takvimleri de ayrı yönetilir. TDV yıl içi yurt dışı organizasyonu için örneğin iki ila dört haftalık genel bir süre verir ve saha koşullarıyla değişebileceğini belirtir. [TDV kurban açıklamaları](https://tdv.org/tr-TR/faaliyetlerimiz/kurban/) · [TDV yıl içi yurt dışı vekâleti](https://bagis.tdv.org/kurban/vekaleten-kurban-yurt-disi-15)

### Panelden yönetim

| Sorumlu | İşlem | Ekranda kontrol edilecek sonuç |
|---|---|---|
| Kampanya yöneticisi | Dönemi, operasyon bölgesini, ürünü, para birimini, geçerlilik tarihini ve hisse birim fiyatını girer. İkinci yetkili fiyatı yayımlar. | Yeni sipariş geçerli fiyatı alır. Önceki siparişte birim fiyat ve adet korunur. |
| Bağış kabul ve finans | Ödeyen bağışçıyı seçer, hisse adedini ve kişi adına vekâlet kapsamını kaydeder. Kısmi veya tam ödemeyi bankadan gelen kayıtla mutabık kılar. | Ödeme bekleyen, vekâleti eksik ve tahsise hazır kayıtlar ayırt edilir. |
| Operasyon sorumlusu | Saha, hayvan, tür kuralı ve kapasiteyi kaydeder. Aynı sahadaki hayvanlardan çalışma grubu oluşturur ve onaya sunar. | Aynı hayvan iki aktif grupta görünmez. |
| Plan sorumlusu | Operasyon için otomatik plan taslağı oluşturur. Sistem sipariş tarihine göre uygun hisseleri aynı ürün ve tür kuralındaki boş yerlere dağıtır. | Her satırda hisse, hayvan ve yer veya engel nedeni görünür. Boşluk kalmazsa sonraki hisseler bekler. |
| İkinci yetkili | Gerekçeli yer değişikliklerini ve istisnaları inceler. Onaydan sonra kesinleştirme sırasında uygunluk ve sürümler tekrar denetlenir. | Aynı yer iki hisseye satılmaz. Kesinleşmiş kayıt düzeltmesi iz bırakan geri alma sürecine gider. |
| Saha personeli | Telegram’daki Görevler ekranında kendisine atanmış işi grup başlığı altında bulur veya grup etiketini okutur. İlgili hayvanın görevinden video seçer. | Dosya doğru görev kimliğine bağlanır. Genel faaliyet videosu formu bu ilişkiyi kurmaz. |
| Merkez ve bağışçı | Yetkili kişi gerçekleşme, yayın izni ve medya kapsamını inceler. Bağışçı kendi kaydına bağlı onaylı duruma ve paylaşılabilir içeriğe erişir. | Dosya yükleme, inceleme, yayın ve bildirim kayıtları ayrı izlenir. İade veya geçersiz plana bağlı görüntünün erişimi tekrar değerlendirilir. |

Örneğin aynı ürün ve türde 15 uygun hisseye karşılık 14 onaylı boş yer varsa taslak 14 öneri ve bir kapasite istisnası üretir. Koordinatör yeni uygun kapasite sağlayabilir. Bir kişi birden fazla hisse aldıysa bugünkü sıralama bütün hisselerinin aynı hayvana veya bölgeye düşmesini garanti etmez. Belirli bir ülke taahhüdü varsa satış o bölgeyi temsil eden kampanya üzerinden açılmalıdır.

### Su kuyusunda katkı ve teslim

Cansuyu tam kuyu, hisseli kuyu ve havuz seçeneklerini ayrı açıklar. İHH, herhangi bir tutarla su çalışmalarına katkı yapılabildiğini, kullanıma açılışta uzman raporu hazırlandığını, fotoğrafların bağışçıya ulaştırıldığını ve bakım sorumluları belirlendiğini bildirir. Bu nedenle havuza bağış yapan kişiye belirli bir kuyunun tamamını finanse ettiği söylenemez. [Cansuyu bağış modelleri](https://cansuyu.org.tr/tr/Su-Kuyusu) · [İHH su kuyusu soruları](https://ihh.org.tr/sss/su-kuyulari)

ERP’de sorumlu önce proje, saha, hedef tutar, para birimi ve finansman modelini tanımlar. Tam sponsor için tek proje ürünü, sabit katkılar için kapasite ve birim fiyat, esnek bağışlar için tutar girilen ürün kullanılır. Örneğin 20 eşit katkılı bir projede 12 teyitli ve 3 bekleyen pay varsa teyitli oran %60’tır. Teknik ilerleme ayrıca onaylanmış aşama ağırlıklarından hesaplanır. Fonlama %100 olduğunda kuyu otomatik olarak teslim edilmez. Önerilen aşamalar saha kabulü, yapım raporu, su kontrol belgesi, yerel teslim ve bakım sorumlusunun kaydıdır. Kamuya açık tabela adı ayrıca doğrulanmalıdır. Teslim videosu ve açılış fotoğrafı proje aşamasından erişilir.

### Kapsam ve karar

Mevcut etiketin hedefi hayvan veya onaylı saha grubudur. Kişisel adak için önerilen yeni hedef her siparişin ilgili hissesidir. Aynı kişi adına iki ayrı tarihte alınan adak iki bağımsız takip kaydı oluşturur. Basılı QR ve barkod aynı opak değeri taşır. İsim, telefon, vekâlet metni ve medya adresi etikete yazılmaz. Atama değişirse etiket güncel yetkili göreve çözümlenir. İptal, iade, süresi biten vekâlet ve kesinleşmemiş atama senaryolarında görev ve medya erişimi engellenir. Bu genişletme için hedef seçimi, PostgreSQL ilişkisi, iptal/yeniden basım ve çapraz dernek testleri birlikte kabul edilmelidir.

Bir saha grubuna topluca yüklenen videonun hangi hayvanları kapsadığı her zaman belli değildir. Bu sürümde personel grup içinden görev seçer. Böylece bir hayvanın videosunun aynı saha grubundaki diğer hayvanların hissedarlarına yanlışlıkla açılması önlenir. Kurumların kendi iç sıralama yöntemleri ve kullanıcının derneğindeki fiilî vekâlet devri, adak teslim süresi ve bildirim politikası kamu kaynaklarından doğrulanamadı.

### Kurban kaydında bağışçı seçimi ve veri giriş standardı

Kamuya açık örnekler ERP’deki bağışçı siciliyle vekâlet sahibinin aynı kavram olarak ele alınmasını gerektirmiyor. TDV, vekâletin kimin adına yürütüleceğine ilişkin bilgilerin girilmesini ister. Kızılay ve İHH, işlem bilgisi için iletişim kanalı kullanır. Bunlar kurumların kendi iş akışlarıdır. Başkası adına yapılan bir işlemde ödeme yapan, adına işlem yapılan kişi ve bilgilendirme alıcısı gerektiğinde ayrı kayıtlarla temsil edilir. Doğrudan kurban kayıt formundaki bağışçı seçimi mevcut bağışçı sicilini bağlar. Belgeli vekâlet ayrı operasyon akışında kaydedilir. [TDV vekâleten kurban](https://bagis.tdv.org/kurban/vekaleten-kurban-yurt-ici-14) · [Kızılay kurban soruları](https://www.kizilay.org.tr/SSS?id=5) · [İHH kurban soruları](https://ihh.org.tr/sss/kurban)

Kayıt görevlisi önce sicilde ada veya kayıt numarasına göre arar. Eşleşme yoksa aynı iş akışında yeni bağışçı kaydı açar ve kurban formuna döner. Form, kayıt kaynağına göre üye seçimi veya kişi ve kurum adını gösterir. Telefon ve e-posta temel iletişim alanlarıdır. e-Alındı, adres, aydınlatma ve iletişim tercihleri kendi bölümlerinde açılır. Ülke mevcut doğrulama için gereklidir ve adres bölümünün özetinde görünür. e-Alındı bilgileri seçildiğinde koşullu doğrulama devreye girer. Bu düzen, form alanlarının işlem amacına göre sorulması ve isteğe bağlı alanların açıkça işaretlenmesi ilkelerini uygular. [GOV.UK form yapısı](https://www.gov.uk/service-manual/design/form-structure) · [Baymard zorunlu ve isteğe bağlı alanlar](https://baymard.com/research-articles/required-optional-form-fields) · [KVKK veri işleme envanteri rehberi](https://www.kvkk.gov.tr/SharedFolderServer/CMSFiles/224af10e-ff71-4cc9-9e18-c6c142f8da05.pdf#page=11)

Kampanyasız manuel grup ekranında her grup bir hayvanı temsil eder. Yönetici türü seçince planlama kapasitesi küçükbaşta bir, büyükbaşta yedi olarak hesaplanır. Büyükbaş taslağı yediye ulaşmadan kaydedilebilir. Grup saklanırken aynı üst sınır sunucuda uygulanır. Önceki kayıtlar açılabilir. Sınırı aşan eski gruplar düzeltilene kadar yeniden kaydedilemez. [Din İşleri Yüksek Kurulu kurban açıklaması](https://www.diyanet.gov.tr/icerik/44984) · [TDV kurban açıklamaları](https://tdv.org/tr-TR/faaliyetlerimiz/kurban/)

## 10. Dernek yazılımlarının karşılaştırılması · 29 Aralık 2026

İnceleme, ürünlerin kamuya açık özellik sayfaları ile bu depodaki uygulama servislerini, ekranları, PostgreSQL ilişkilerini ve kabul testlerini karşılaştırır. Üreticilerin beyanları satın alınmış lisansla sınanmadı. Bir ürün sayfasında anılmayan işlev o üründe eksik kabul edilmedi. ERP'nin çalışması için dış kuruluşlarla sözleşme gerektiren özellikler ayrı değerlendirildi.

| Ürün ve kaynak | Dikkat çeken işlev | Dernek ERP’de karşılığı | Kalan iş ve doğrulama ölçütü |
|---|---|---|---|
| [Aidango](https://www.aidango.com/tr/sistem-ozellikleri/ayni-yardimlar) | Dönem, vekâlet, bölgesel hisse dağılımı, hissedara özel görüntü ve stok takibi | `AidService`, `QurbaniFieldService` ve `ShareLifecycle` ile doğrudan kayıttan tekil hisseye geçiş. `FieldMediaService` ile onaylı görev üzerinden özel yayın. Ayni yardım stok hareketleri ayrı. | Ürün ve yararlanıcı düzeyinde saha teslimi ile ilgili parti, tartım veya miktar bilgisini kendiliğinden üretmeyin. Yetkili kabul belgesiyle stok çıkışına ve dağıtım kayıtlarına bağlanması için ayrı tasarım gerekiyor. |
| [Optiway](https://www.optiwaysolutions.com/kurban/) | Tedarikçi teklifleri, taşıma ve personel maliyeti, hisse başı maliyet, manuel ve otomatik eşleştirme | `CampaignCatalogService` fiyat ve kapasite sürümünü, `CampaignAllocationService` grup ve küpe atamasını, `OperationReportService` tahsilat ve iadeyi izliyor. | Tekliflerden bütçe sürümü, belgeli fiili gider, bölge bazında plan ve gerçekleşen maliyet farkı eksik. Birim bağış fiyatı gerçekleşen maliyet olarak kullanılamaz. |
| [Dernekcell](https://dernekcell.com/dernek-yonetim-program-ozellikleri.html) | Bankadan hareket okuma, hesap dökümü aktarımı, üyeyle eşleştirme ve aidat takibi | `AccountingService.ImportStatementAsync` ve `MatchAsync` ile dosya ve kullanıcı kontrollü eşleştirme. `DonationFormEndpoints` IBAN, QR ve havale referansı üretiyor. | Banka hareketi çeken canlı bağlayıcı doğrulanmadı. Gelen hareket için hesap, döviz, tutar ve para transferi referansı tekilleştirilmeli. Birden fazla aday ve kısmi ödeme ayrı beklemeli. |
| [Konsiyon](https://konsiyon.com/dernek-vakif-yonetim-programi) | Üye borcunu görme, kartla ödeme ve havale eşleşmesi | Üye ve aidat ekranları, talep ve ikinci kullanıcıyla mutabakat mevcut. `DonationChannel` ödeme türünü tanımlar. | Kart oturumu, ödeme hizmeti sağlayıcısının teyidi ve ters ibraz süreci için etkin bir uçtan uca sağlayıcı akışı gösterilemedi. Ödeme tipi seçimi başarı kabul edilmiyor. |
| [CiviCRM](https://docs.civicrm.org/user/en/latest/common-workflows/deduping-and-merging/) | Eşleşme kuralları, aday incelemesi ve kayıt birleştirme | `MemberService` ve `DonorProfileRules` ile üyelik, ülke ve kimlik kontrolü. Yeni benzer kayıt filtresi adla birlikte telefon veya e-postayı da karşılaştırır. | Birleştirme öncesinde ana sicil, kaynağın değişmez mali geçmişi, farklı rızalar, CRM ve davet oturumları için ayrı karar ve geri alma tasarımı gerekli. İnceleme tek başına sahipliği değiştirmez. |
| [Donorbox](https://donorbox.org/product/quick-donate) | Bağışçının dönemsel katkısını, işlem geçmişini ve belgelerini kendisinin yönetmesi | Üye portalı, belgeli üye dışı erişim, sipariş ve makbuz takibi mevcut. | Sürekli ödeme planı oluşturma, duraklatma, tutar değiştirme ve iptal henüz sağlayıcıyla doğrulanmadı. `StandingOrder` etiketi bir tahsilat talimatı oluşturmaz. |
| [Dernek Yazılım](https://www.dernekyazilim.com/hakkimizda-551) ve [Planor HQ](https://planorsoft.com/tr/hq) | Ortak WhatsApp hattı, CRM, ekip çalışması ve kişiye özel bildirim | `DonorRelationshipService` CRM ve erişim bağlarını, `DonorInvitationDelivery` yapılandırılan e-posta ve SMS kanallarını yönetiyor. Telegram saha ataması mevcut. | Kurumsal WhatsApp gelen kutusu, konuşma ataması, kanal izni ve sağlayıcı teslim olayı aynı kayıtta izlenmiyor. Profil bağlantısı gönderim kanıtı sayılmaz. |
| [STK PRO](https://www.stkpro.com.tr/) | Aşama takibi, kişiye özgü saha medyası ve belge üretimi | `FieldTaskService` görev geçmişi, `FieldMediaService` inceleme ve yayın, `DocumentPrintService` belge çıktısı sunuyor. | Gerçek saha cihazında çevrimdışı tekrar, kesintili büyük dosya aktarımı ve kişisel teslim bildirimi pilotu gerekli. Portalda yayına açma ile harici teslimin ayrı zamanları tutulmalı. |

### İş akışı bazında uygulama sırası

1. **Para, kayıt sahibi ve paylaşım doğruluğu.** Aynı komutun iki talep açması, aynı belgenin hem doğrudan hem siparişte sayılması, yanlış kişiyle bağ kurulması ve ortak grubun parçalanması ilk öncelikti. Bu sürümdeki değişiklikler ve PostgreSQL kanıtları [geliştirme planında](DEVELOPMENT-PLAN.md) yer alır.
2. **Açık kalan operasyonel kontroller.** Dernek öncelikle yetkili kullanıcılara eski kayıtlardaki eksik tahsilat bağlarını ve olası mükerrer sicilleri inceletmeli. Ardından saha cihazı ve bağışçı daveti için kontrollü pilot yapılmalı. Pilotun kabul ölçütü, gönderim tekrarlansa da tek görev olayı ve yetkisiz kullanıcıya kapalı gerçek dosyadır.
3. **Sağlayıcı bağımlı tahsilat.** Banka ve ödeme kuruluşu seçilince deneme hesabında yinelenen bildirim, farklı para birimi, kısmi ödeme, iade ve iptal sınanmalı. Muhasebe ve bağış toplamları birlikte doğrulanmalı. Canlı etkinleştirme ayrı karardır.
4. **Maliyet ve dağıtımın tamamlanması.** Mevcut satın alma, stok, proje, finans ve kanıt kayıtlarıyla çalışılmalı. Kesinleşmiş hisse sayısı, onaylı saha görevi sayısı, stoktan çıkan ürün ve teslim alan kişi sayısı dört ayrı ölçüdür. Her biri için kaynak belge ve düzeltme zinciri olmadan toplu teslim sonucu türetilmemeli.
5. **Bağışçı sürekliliği.** Düzenli ödeme sağlayıcısı, kanal izinleri ve kurumsal mesaj işleme tasarımı onaylandıktan sonra üyenin kendi katkısını yönetmesi, bildirim tercihi ve teslim raporu geliştirilebilir.

Bu maddeler yeni bir geliştirme fazı başlatmaz. Kapsam, kurumun onayladığı tasarıma, dış erişimlere ve kabul verilerine bağlıdır.
