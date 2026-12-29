# Dernek ERP — Teknik Mimari ve Modül Tasarımı

**Sürüm:** 1.0 · **Durum:** Tasarım, onay bekliyor · **Bağlam:** DernekOtomasyonu ERP / 11.12.2026

Bu doküman bir uygulama planıdır, mevcut özelliklerin uygulanmış olduğunu iddia etmez. [ANALYSIS](ANALYSIS.md) mevcut kaynak incelemesi, [DATABASE](DATABASE.md) önerilen mantıksal şema, [API](API.md) API sözleşmesi, [DEVELOPMENT-PLAN](DEVELOPMENT-PLAN.md) aşama ve kabul planıdır.

## 1. Ürün ve mimari kararlar

Kurban ve su kuyusu işlemleri mevcut dernek otomasyonunun kampanya, fonlama, saha görevi, belge ve denetim altyapısını kullanır.

- Tek ERP host / modüler monolit; mevcut .NET ve EF Core korunur. Her kurulumda yalnız PostgreSQL kullanılır; tek migration seti ve tek veritabanı. Yeni mikroservis, ikinci veritabanı veya frontend framework eklenmez.
- Operasyon kayıtları `Dernek.Domain/Entities`, uygulama servisleri `Dernek.Business/Services` altında yer alır. Veri yapılandırması Data, API uçları Web, ekranlar Client projesinde ilgili modüle eklenir.
- İlgili iş alanları: **Campaign/Commerce**, **Qurbani**, **FieldOperations**, **WaterWell**, **Media/Evidence**, **Communication**, **Reporting/Audit**. Modüller bağımlılık sözleşmeleriyle konuşur, birbirlerinin tablolarını doğrudan değiştirmez.
- Aynı uygulama komutları web UI ile API tarafından çağrılır. Mevcut Blazor yönetim ekranlarında mevcut ortak bileşenler kullanılır. Mini App ve bağışçı takibi merkezi API sözleşmesine bağlıdır. Tek iş kuralı implementasyonu; Blazor sunucu üzerinde aynı handler'ı, dış istemci HTTP adapter'ı çağırabilir. Disconnected mobil istemci doğrudan DB erişemez.
- Mevcut Donor, Campaign, ProjectEvent, HrStaff, OrganizationTeam, TelegramSettings, TelegramVideo, CrmContact, Donation, CashflowEntry, LedgerEntry, EvidenceDocument, PrivacyDocument/PrivacyEvent, AuditLogEntry korunur; ikinci sicil/finance/CRM bot açılmaz.
- Mevcut QurbaniRecord eski veri ve ekran uyumluluğu içindir. Yeni işlemlerin hisse kaynağı Share'dir. Eski kurban ekranı mümkün olduğunda hisse sicilinin okuma modeline yönlendirilir; geçiş boyunca mükerrer yazma yasak.
- Kampanya yönetimi mevcut `/association/modules/campaigns-funding` ekranından açılır. Kurban, proje, Telegram ve üye işlemleri ilgili ekranlardan yürütülür.
- Derneğin mevcut aktiflik durumu ve erişim profilleri geçerlidir. Operasyon ayarları dil, saat dilimi ve iş kurallarını kapsar.
- TR/EN i18n kaynakları, İngilizce enum adları ve Türkçe XML açıklamalar; kullanıcıya yerel saat/para gösterimi, depo UTC. Afrika tek ülke/saat dilimi değildir; her saha ülkesi/bölgesi ayrı ayarlanır.
- Kurban işlemlerinde dinî, veterinerlik, hukuk, yerel hayvan refahı ve yetkili saha prosedürlerinin uygunluğu uzmanlarca doğrulanmalıdır. Yazılım yalnız görev, kapasite, onay, zaman ve kanıt kayıtlarını yönetir; fiziki işlem yöntemi öğretmez veya otomatik uygulatmaz. Su kuyusu teknik/sağlık uygunluğu yetkili saha uzmanı belgelerine dayanır.

### Bileşen ilişkisi

```mermaid
flowchart LR
    A[Dernek / yönetim Blazor] --> UC[ERP uygulama komutları]
    B[Bağışçı portalı] --> API[Merkezi versioned API]
    C[Telegram Mini App] --> API
    T[Telegram Bot] --> IN[Webhook inbox]
    IN --> UC
    API --> UC
    UC --> ERP[Mevcut ERP servisleri]
    UC --> DB[(DernekDbContext)]
    ERP --> DB
    DB --> OB[Durable outbox / iş kuyruğu]
    OB --> W[Background worker]
    W --> DB
    W --> M[Ortak medya storage]
    W --> N[Telegram / bildirim adapterları]
    API --> Q[Read models / yetkili sorgular]
    Q --> DB
```

### Domain sahipliği

| Kaynak | Tek otorite | Modülün sorumluluğu |
|---|---|---|
| Kimlik, kişi, dernek | ERP Auth/Member/Donor/Team/CRM | Erişim scope'u, doğrulanmış actor eşlemesi, sahiplik |
| Bağış ve ödeme | FinanceService + AccountingService | Sipariş, ödeme dağıtımı, etkin hak türetimi |
| Kampanya ve proje | Campaign / ProjectEvent | Uzantı, ürün fiyatı, kapasite, hedef/konum |
| Operasyon payları | CampaignOrderLine + Share / WaterContribution | Adet/pay kimliği, hak, yaşam döngüsü |
| Fiziksel saha kaydı | CampaignAnimal / WaterProject / FieldTask | Görev, onay, kanıt ve kapanış |
| Medya | MediaAsset + bağlantılar; eski TelegramVideo/Event'e referans | Yetkili inceleme, paylaşım |
| Bildirim | Notification + teslimat/outbox | Kanal adapter, tekrar ve teslim kanıtı |
| Audit | ERP AuditLogEntry + AuditDetail | Actor, nesne, neden, correlation, olay geçmişi |

## 2. Çok kiracılılık ve roller

**Tenant sınırı:** Api ve handler'da actor principal'dan tenant belirlenir. TenantId URL/query/body ile yetki kazanmaz. Her tenant entity için explicit tenant predicate + composite FK. Context yoksa tenant işlemine 401/403; platform global okuma ayrı ve denetlenebilir. Kayıt adı/telefonu/Telegram kullanıcı adı geçerli yetki veya join anahtarı değildir.

Mevcut 3 UserRole'u gereksiz yere çoğaltma. Aşağıdaki iş rolleri **önerilen yetki profili/scope**'larıdır; yeni global UserRole enumları olması gerekmez. Saha/donor principal için kısıtlı oturum: TenantAdmin cookie verilmez.

| Kısaltma | Rol / sorumluluk | Nesne kapsamı |
|---|---|---|
| PA | Platform Admin | Tenant aktivasyonu/sağlık, explicit impersonation; otomatik saha/finans onayı yok |
| TA | Dernek Yöneticisi | Tenant içi yapılandırma, rol atama, operasyon taslağı onayı; yetki profiline bağlı |
| FM | Finans görevlisi | Donor/order tahsilat, ERP finance yetkisi; saha personeli için kapalı |
| OM | Operasyon yöneticisi | Sezon, fiyat önerisi, kapasite/plan, ekip atama |
| RM | Bölge sorumlusu | Atanmış bölge/projeler; diğer bölgelerde yok |
| FL | Saha ekip lideri | Kendi takım görevleri, ekip içi rapor, denetimli iş akışı |
| FS | Saha personeli | Yalnız kendisine atanmış görev ve ilgili asgari operasyon bilgisi |
| MR | Medya inceleyicisi | Yetkili tenant/bölge medya; yayımlama ve kişisel veri kontrolü |
| DR | Bağışçı | Sadece kendi donor/order/share/contribution ve yayımlanmış kanıt |
| AU | Denetçi | Yetkili kapsamda salt okunur, günlük denetimi; edit/silme yok |

Yeni AccessGrant, StaffIdentity, FieldTeamMember, TaskAssignment, DonorAccess ve Telegram kimlik eşlemesi yetkiyi somutlaştırır. Örnek permission anahtarları: Campaign.Manage, Pricing.Publish, Donor.Read, Finance.Post, Proxy.Verify, Allocation.Plan, Allocation.Approve, Task.Assign, Task.Execute, Media.Review, Media.Publish, Water.Approve, Notify.Dispatch, Audit.Read, Access.Manage. İnceleyen ve oluşturan ayrı kişiler gerektiğinde engine doğrular; yetki iptali session/offline sync aşamasında yeniden kontrol edilir. Varsayılan deny; mevcut ERP profili tek başına saha rolü sağlamaz.

## 3. Birleşik domain yaşam döngüsü

Sipariş / finans / vekâlet / hisse / hayvan / grup / görev / medya / teslim **bağımsız durum makineleridir**; bunları tek status'a sıkıştırma.

- Campaign operational: Draft → Approved → Active → Closed/Cancelled (ERP Campaign durumundan ayrı operasyonel kapasite). Geriye dönük değişiklik yok.
- Order: Draft → Reserved → AwaitingPayment → Funded → Fulfilled; Expired/Cancelled/RefundPending/Refunded istisna akışları. Fonlama durumu tutar bazında derived; iptalde sadece finans servisinden onaylı ters kayıt.
- Proxy: Pending → Received → Verified; Revoked/Rejected → uygun iş akışı. Kurban operasyonu öncesi zorunlu olup kapsam, süre ve tür yetkili dernek kurallarından gelir.
- Hisse: Reserved → Funded → Eligible → Allocated → InOperation → Completed → Delivered. Hisse ücret/vekalet şartları ayrı doğrulanır; iptal/iade yalnız güvenli aşamada ve denetimle. Durum projection'ı ödeme, vekâlet, allocation ve kanıt olaylarından üretilir; kullanıcı istediği status'u set edemez.
- Animal: Draft → Available → Assigned → Ready → RecordedInOperation → RecordedCompleted; Unavailable/Cancelled istisna. Sadece onaylanmış gerçek operasyon kayıtlarına dayanır.
- Group: Draft → Approved → Active → Completed/Cancelled; grup onayı atomik.
- Field task: Draft → Assigned → Accepted → InProgress → Submitted → Approved; NeedsCorrection / Reassigned / Cancelled. Başlatma ve tamamlanma, yetkili saha personelinin **olay kaydı**dır; hata/istisnada durdurma ve yetkili değerlendirmesi gerekir.
- Media: PendingUpload → Uploaded → Processing → Ready → UnderReview → Approved → Published; Failed/Rejected/Withdrawn. Upload ≠ tamamlanmış operasyon ≠ bağışçıya yayın.
- Water project: Draft → Fundraising → Funded/Approved → InProgress → Commissioned → Delivered → Closed; funding ile teknik proje onayı ayrıdır.
- Notification: Pending → Sending → SubmittedToProvider → Delivered(if provider evidence) / Failed / Suppressed; API success tek başına okundu/teslim edildi anlamına gelmez.

### Hisse cardinality ve örnek

`Donor 1:N CampaignOrder 1:N CampaignOrderLine; line 1:N Share; Share 0:1 aktif Allocation; CampaignAnimal 1:N AnimalSlot; slot 0:1 aktif allocation; group 1:N animal; field task N:1 group/animal/project-stage; media N:M share`.

Örnek (kapasite sadece örnek ve yetkili kurala bağlı): Bir siparişte bağışçı A 3, B 2, C 2 ayrı kurban payı talep eder. Ödeme ve vekâlet uygunsa farklı donorlara ait 7 pay, kapasitesi 7 seçilmiş aynı hayvana unique slotlar üzerinden bağlanabilir. Hayvan bir operasyonda bir gruba aittir. Grup görevinin kanıt videosu bir kez yüklenir; onaylı yayın sırasında kapsamı doğrulanmış 7 share linki açılır. A yalnız kendi 3 payını ve onaylı videoyu görür, B/C kişisel bilgilerini göremez. Video dosyası 7 kez çoğaltılmaz. Bağışçının 8. hissesi başka hayvana atanabilir. Kapasite 1 seçilen bir hayvanda yalnız bir pay; kapasite/kurallar tür bazında uzman onayı ve versiyonla kontrol edilir.

Su kuyusu projesinde donor D ve E farklı sipariş/pay veya esnek katkı ile aynı ProjectEvent'e fon sağlar. Tek kurban hayvanı ilişkilendirmesi yok; WaterContribution pay kimlikleri ve ödeme paylaşımı ayrı tutularak proje net fonu hesaplanır. Milestone/teslim kanıtı onaylı katkılara yayınlanabilir.

## 4. Otomatik operasyon motoru (taslak → onay → kesinleştirme)

**Örnek yönetici komutu:** “2027 Kurban Organizasyonu için plan hazırla”. Komut gerçek fiziki operasyon başlatmaz, sadece ERP atama taslağı üretir.

1. Yetkili yönetici sezon/campaign/region kapsamı ve fiyat/kapasite kuralı versiyonunu seçer. PlanRun oluştur: filter snapshot, input set hash/version, başlatan, correlation/idempotency key.
2. Ödeme dağıtımı tam, onaylı vekâlet, açık kampanya, doğru ürün/konum, daha önce atanmadı koşullarıyla Eligible paylar alınır. Eksikler ayrı PlanIssue (unpaid, proxy missing/revoked, capacity, staff unavailable, location mismatch, cancellation, stale version) olarak raporlanır; paylar zorla atanmaz.
3. **Deterministik, tekrar çalıştırılabilir** planlama: payları tenant/campaign/season/product/region uygunluğuna göre kümele, sıra kuralı (ör. onay zamanı ardından GUID) ve mevcut onaylı kapasite slotlarına göre taslak atamalar. Fiziki hayvan uygunluğu yetkili değerlendirme kaydından gelir; motor uygunluk kararını kendi vermez.
4. Önerilen grup ve saha görevleri, rol/yetki/bölge/kapasite/çalışma uygunluğu ile eşleştirilir; otomatik task atama sonucu **taslak**. QR kodları yalnız commit sonrasında oluşturulur/etkinleşir.
5. Yönetici preview: 5.000 hisse örneğinde sayfa/batch, kapasite toplamı, eşleşenler, istisnalar, takım yükü, plan farkı. Manuel düzeltmeler taslakta versiyonlu ve açıklamalı. Başka yetkili planı onaylar; plan hazırlanırken ödeme/vekalet veya kapasite değişmişse onay commit edilmez, yeniden plan istenir.
6. Commit transaction: kaynak versiyonlarını ve tenant kapsamını yeniden doğrula; slot uniqueness ve share eligibility; grup/atama/task kayıtları ve Outbox eventleri **tek tutarlılık sınırında**. Büyük plan için bağımsız operasyon grupları batch olarak atomic commit (her batch yeniden doğrulanır); plan durumunda kısmi başarısızlık görünür, başarılı gruplar tekrar commit edilmez. Bir batch pay veya slotu kısmen yazamaz. Onay tek başına dış çağrı yapmaz.
7. Worker Outbox'tan QR ve görev Telegram bildirimi oluşturur; iş kabul/operasyon olayları geri gelir. Bildirim hatası commit'i geri almaz; retry ve yönetici uyarısı. Video işleme/inceleme bitince pay bağlantısı ve yayımlama taslağı; bağışçı bildirimleri ancak yetkili yayın ve izin sonrası.
8. İptal/geri alma yalnız fiili iş kaydı başlamamış grup için kontrollü release ve event; gerçekleşmiş operasyon silinmez, düzeltme/reconciliation kaydı oluşturulur. Finansal işlem geri alınması ERP'de ters kayıt. Taslak oluşturma dış bildirim veya finans kaydı yaratmaz.

Plan motoru iş alanı komutlarıyla çalışır, generic AutomationRule'ı tekrar yazmaz: var olan otomasyon UI gösterimi ve AuditHelper kullanılır; durable scheduler/outbox eklenecektir.

## 5. Modül kataloğu — 27 kullanım senaryosu

Aşağıdaki her modül ayrı işlev ve bağımlılık sınırına sahip. Tabloların ve API kodlarının ayrıntısı diğer iki dokümanda. Roller bölüm 2'de; her işlem tenant eşleşmesi, permission, scope ve status kontrolünden geçer. Oto = otomasyon; Hata = hata senaryosu; Test = minimum kabul testleri. Tablolar önerilen yeni operasyon tabloları, italik kullanmadan yazılan ERP adları mevcut.

### M01. Kampanya Yönetimi
- **İşlev:** Kurban sezonu, su kuyusu, gelecekte diğer yardım türleri için operasyonel kampanya ayarları; yayın, dönem, hedef, ürün, lokasyon, limit ve izin durumu.
- **Tablo/ilişki:** Campaign 1:0..1 CampaignOperation; CampaignOperation 1:N CampaignProduct; Campaign/ProjectEvent ve Donation ilişkileri korunur. OperationSite ve CampaignSeason rule versiyonu.
- **API:** C01–C05, PR05–PR06. **Roller/yetki:** TA/OM oluşturur, TA onaylar; FM mali/izin kontrolü; DR yalnız yayınlanmış özet.
- **Akış/oto:** Draft → ERP izin kontrolü → approved/active; süre/kapasite/izin sona erince yeni rezervasyon kapatılır, bekleyen işler raporlanır.
- **Hata/test:** kapalı, tenant dışı veya izinsiz kampanya 409/404; tarih çakışması, onay dışı fiyat, kapanışta açık sipariş; kampanya başka tenant'ta görünmemeli.

### M02. Bağışçı Yönetimi
- **İşlev:** Mevcut Donor/Member sicilinden seçim, CRM bağlantısı, kurban vekâleti iletişim kanalı, geçmiş ve portal erişimi. Kurumsal bağışçı temsilcisi bilgisi ayrı.
- **Tablo/ilişki:** Donor 1:N CampaignOrder; Donor 1:N DonorAccess; ActorLink CRM/Telegram kimliğiyle yalnız doğrulanmış link. PrivacyEvent ve Donor izinleri korunur.
- **API:** D01–D05. **Roller/yetki:** FM/TA yetkili sicil, DR kendi kayıtları, FS sadece görev için asgari kod/sayım, PII göremez.
- **Akış/oto:** Donor seçiminden veya mevcut MemberService ile sicil açılışı → kimlik/iletişim doğrulaması → erişim linki; aynı isimle otomatik birleştirme yok.
- **Hata/test:** mükerrer ve belirsiz kimlik → manuel inceleme; iki aynı isim farklı ID; kurumsal temsilci, tenant dışı donor, izin geri çekme; yetkisiz portal sorgusu.

### M03. Bağış ve Tahsilat Yönetimi
- **İşlev:** Sipariş fiyat sözleşmesi, toplam, kısmi/tam ödeme, dekont, mutabakat, iade/ters kayıt; ERP finance tek otorite.
- **Tablo/ilişki:** CampaignOrder 1:N CampaignOrderLine ve PaymentAllocation 1:1 Donation (bir Donation yalnız bir order'a uygulanır; bir order birden fazla ödeme); CashflowEntry/LedgerEntry mevcut, FinancialEvent ters kayıt referansı.
- **API:** O01–O07. **Roller/yetki:** FM işlem; farklı onaylayıcı gerekli politika; DR sipariş/ödemeyi bildirir; FS finans erişimi yok.
- **Akış/oto:** fiyat snapshot → pending Donation/Cashflow ortak transaction → mevcut ConfirmDonation → outbox PaymentConfirmed → order paid derived ve pay eligibility; iptal/iade ERP ters kayıt, release yalnız başlamamış pay.
- **Hata/test:** mükerrer ödeme ref, kısmi ödeme, yanlış para, kapalı mali dönem, yabancı kaynak kanıtı yok, eşzamanlı onay, tam ödeme sonrası tekrar; toplamlar ve mizan değişmeden idempotency.

### M04. Vekâlet Yönetimi
- **İşlev:** Pay veya sipariş için yetkilendirme/vekalet belgesi, veren/alan kimlikleri, kapsam, tür, tarih, yöntem, revocation.
- **Tablo/ilişki:** ProxyAuthorization N:1 CampaignOrder; ProxyShare N:M proxy-share; EvidenceDocument FK. Aktif doğrulama sürümü/bağı iptalde geçerliliğini kaybeder.
- **API:** V01–V04. **Roller/yetki:** FM/OM kayıt, yetkili TA/OM doğrulama; DR kendi vekâleti, FS sadece eligible bilgisi.
- **Akış/oto:** Received → belge kontrolü → verified; ödeme ve vekâlet varsa eligible. Geri çekilme varsa yeni plan/başlatma durur ve plan stale.
- **Hata/test:** yanlış pay/tenant, eksik belge, geçersiz süre, revoke race, bir vekâlet birden çok uygun pay, başlangıç sonrası istisna incelemesi.

### M05. Kurban Organizasyonu
- **İşlev:** Sezon, bölge, onaylı operasyon planı, kapasite, görev/kanıt ve kapanış takibi; legacy QurbaniRecord read bridge.
- **Tablo/ilişki:** CampaignSeason 1:N CampaignOperation; PlanRun/Issue/Item, CampaignAnimal/Group/Share; LegacyLink.
- **API:** Q01–Q05, PL01–PL05. **Roller/yetki:** TA/OM plan ve onay ayrımı; RM kendi bölge.
- **Akış/oto:** sezon aç → eligible pay listesi → taslak → onay → commit → saha ve yayın durumları → kapanış; plan başlangıcı geri alınamaz fiili işlem değildir.
- **Hata/test:** karma yılı/türü/region, açık mutabakat veya eksik kanıt, plan yeniden çalıştırma; 5.000 pay hacim ve draft/commit concurrency.

### M06. Büyükbaş ve Küçükbaş Yönetimi
- **İşlev:** Ürün/tür bazında onaylı kapasite kuralı, versiyon ve aktivasyon; büyük/küçükbaş ayrı ürün türleri. Gerçek uygunluk yetkili kaynak.
- **Tablo/ilişki:** CampaignSpeciesRule 1:N CampaignProduct (ürün, onaylı kural sürümünü FK ile seçer); CampaignAnimal bağlı immutable rule snapshot; slot sayısı onaylı kapasiteye göre.
- **API:** SP01–SP03. **Roller/yetki:** OM taslak, TA uygunluğu onaylar. FS kural değiştiremez.
- **Akış/oto:** kural taslağı → uzman/kurul kanıtı → yayın → hayvan kaydında snapshot, geçmiş satış etkilenmez.
- **Hata/test:** negatif/uygunsuz kapasite, aktif işlemi değiştirme, eski kural versiyonu; örnek 1 ve 7 slot yalnız konfigürasyon testi, evrensel dinî kural değildir.

### M07. Hisse Yönetimi
- **İşlev:** Bir bağışçının N adet benzersiz payı; her biri ödeme/vekâlet/atama/kanıt/teslim kimliği. Rezervasyon ve iptal.
- **Tablo/ilişki:** CampaignOrderLine 1:N Share; Share 0:1 Allocation; ShareEvent; ProxyShare. WaterContribution farklı tür/kapasite.
- **API:** S01–S04. **Roller/yetki:** FM rezervasyon ve sipariş; OM kapasite; DR kendi payları.
- **Akış/oto:** order line quantity kadar tekil share üret; expiration worker bekleyen kapasiteyi bırakır, paid/eligible kontrolü; kesin kimlik UUID + tenant kod.
- **Hata/test:** fazla rezervasyon, quantity=0, funded olmayan eligibility, iptal sonrası yeniden kullanım, farklı donora share UoW; iki eşzamanlı son slot isteğinden yalnız biri.

### M08. Hisse Fiyatlandırma Motoru
- **İşlev:** Ülke, ürün, kampanya, dönem, para birimi ve geçerli zaman aralığıyla fiyat; onaylı rate snapshot, tutar/yuvarlama.
- **Tablo/ilişki:** CampaignProduct 1:N CampaignPrice; CampaignOrderLine.PriceVersionId ve UnitPrice/Currency/Quantity snapshot; FxQuote gerektiğinde ERP teyidiyle.
- **API:** PR01–PR06. **Roller/yetki:** OM/FM öneri, ayrı TA/ünvanlı onay; DR aktif fiyat sorgusu.
- **Akış/oto:** taslak → publish → select exact match (öncelik tanımlı, çakışma yok) → siparişte snapshot → TTL; eski sipariş fiyatı sonradan değişmez.
- **Hata/test:** çakışan aralık, eksik fiyat, negatif/yuvarlama, farklı para, gün değişimi; paralel publish, geçmiş sipariş değişmez.

### M09. Hayvan Yönetimi
- **İşlev:** Saha hayvan sicili, bölge/etiket/durum, yetkili uygunluk kanıtı, kapasite slotları ve kullanım geçmişi.
- **Tablo/ilişki:** CampaignAnimal N:1 Product/SpeciesRule/Site/Season; 1:N AnimalSlot; slot 0:1 Allocation; AnimalEvent.
- **API:** A01–A06. **Roller/yetki:** OM/RM kayıt, yetkili onay; FS görevi kapsamında salt okunur.
- **Akış/oto:** kayıt → belge/uygunluk onayı → slot üretimi → uygun kapasite havuzu; unavailable durumunda atamalar incelemeye alınır, başladıysa otomatik değiştirme yok.
- **Hata/test:** duplicate tag, yanlış tür/bölge, belge yok, aktif allocation varken kapasite değişimi; cross tenant FK, kapasite invariant.

### M10. Otomatik Hisse Eşleştirme
- **İşlev:** Ücret/vekalet/uygun slot, region ve tür kısıtlarıyla taslak eşleştirme; deterministik preview, onay/commit.
- **Tablo/ilişki:** PlanRun 1:N PlanItem/PlanIssue; Allocation current unique share and slot; AllocationEvent append-only.
- **API:** PL01–PL05 + S03. **Roller/yetki:** OM oluşturur, TA/ayrı OM yetkisi onay; RM scope.
- **Akış/oto:** bölüm 4; eşleşemeyenler issue, yeniden plan taslak, commit uçtan uca transaction; fiziksel operasyon başlamış slot yeniden atanamaz.
- **Hata/test:** stale plan, double commit, concurrent slot reservation, withdrawal, partial batch fail; aynı input aynı taslak; 5.000 pay load.

### M11. Grup Yönetimi
- **İşlev:** Operasyon grubu, hayvanlar, sorumlu site/region/season, plan/iş programı.
- **Tablo/ilişki:** Group 1:N GroupAnimal; aktif hayvan grup üyeliği unique; paylar allocation→animal→group ile türetilir, ayrı kopya yok.
- **API:** G01–G06. **Roller/yetki:** OM/RM oluşturur, TA/OM onay; FS kendi görev grubu.
- **Akış/oto:** plan grup önerisi → kapasite ve uygunluk incelemesi → approved; grubun ilerleme oranı hayvan/kanıt olaylarından türetilir.
- **Hata/test:** iki aktif grup, sezon/region uyuşmazlığı, başladıktan sonra çıkarma, cancel; aynı hayvanın iki gruba paralel atanması reddedilir.

### M12. Ülke ve Bölge Yönetimi
- **İşlev:** ISO ülke kodu, bölge/hiyerarşi, saha lokasyonu, zaman dilimi, aktiflik; dernek bazlı bölge scope'u.
- **Tablo/ilişki:** CountryRef (salt okunur ortak ISO katalog), OperationRegion (tenant/parent/country), OperationSite; Branch bağlantısı optional.
- **API:** L01–L06. **Roller/yetki:** TA/OM; RM kendi region, FS kendine atanmış site.
- **Akış/oto:** master tanımlama → eski Country/Region string mapping → aktivasyon; saat dilimi ile tarih/saat görünümü.
- **Hata/test:** döngülü hiyerarşi, başka ülke parent, tenant dışı site, kullanımda arşivleme; tenant A/B aynı ülke farklı region konfigürasyonu.

### M13. Saha Personeli Yönetimi
- **İşlev:** Mevcut HrStaff sicilinin saha yeterlilik/rol, çalışma kapsamı ve doğrulanmış login/Telegram kimliği.
- **Tablo/ilişki:** HrStaff 1:0..1 StaffIdentity; UserId/Telegram actor link; AccessGrant scope; OrganizationTeam mevcut.
- **API:** F01–F04. **Roller/yetki:** TA/OM davet, RM bölge; FS kendi profilini görür. Telegram CRM kişi otomatik personel değil.
- **Akış/oto:** mevcut personel seç → tek kullanımlık davet/çift doğrulama → aktif saha rolü; işten ayrılma ile access revocation ve task reassign queue.
- **Hata/test:** aynı Telegram kimliğini aynı bot/tenant içinde iki personele bağlama, davet expiry/replay, inactive person; başka tenant kimliği reddedilir.

### M14. Saha Ekibi Yönetimi
- **İşlev:** Var olan OrganizationTeam'in operasyonel dönem/yer/kapasite uzantısı, ekip üyeliği ve lider rolü.
- **Tablo/ilişki:** OrganizationTeam 1:N FieldTeam (saha scope); FieldTeamMember N:M HrStaff/StaffIdentity; site/region FK.
- **API:** FT01–FT04. **Roller/yetki:** OM/RM, FL sınırlı ekip görüntüleme; FS kendi takımı.
- **Akış/oto:** ERP ekip seç → saha dönem üyeleri/availability → aktif; ekip değişiklikleri görevleri otomatik yetkisiz bırakmaz, yeniden atama taslağı.
- **Hata/test:** aynı aktif üyelik, lider yetkisiz, region mismatch, görev varken kaldırma; team FK ve erişim sınırı.

### M15. Otomatik Görev Atama
- **İşlev:** Plan veya manuel görev üretimi, hedef grup/hayvan/su kuyusu evresi, kişi/ekip, süre, kabul/başlatma/rapor/onay; çevrimdışı.
- **Tablo/ilişki:** FieldTask 1:N TaskAssignment/TaskEvent; target XOR; geçmiş atama korunur; active owner pointer. PlanItem task reference.
- **API:** T01–T07, SY01–SY02. **Roller/yetki:** OM/RM planlar, FL ekibi, FS aktif görevi; global user role tek başına erişim değil.
- **Akış/oto:** taslak load/role/site uygunluğu → onay → assignment/outbox → kabul → kayıt → bağımsız onay veya düzeltme; gecikme hatırlatma.
- **Hata/test:** stale task revision, iptal edilen/başkasına ait görev, ekip kapasite yok, ağ kopması, tekrar sync; assignment idempotency ve deactivation.

### M16. QR Kod ve Barkod Yönetimi
- **İşlev:** Hayvan/grup/görev/proje opaque etiketleri, yazdırılabilir görünüm, tarama, yeniden üretim ve revoke.
- **Tablo/ilişki:** TrackingCode target XOR, RandomTokenHash, valid/revoked; ScanEvent actor/task. QR kod PII veya token/secret içermez.
- **API:** QR01–QR04. **Roller/yetki:** OM/RM üretim/yenileme; FS yalnız atanmış hedef tarar, DR kamuya açık olmayan approved proof.
- **Akış/oto:** commit sonrası etiket → tarama → API scope kontrolü → görev/metadata; kayıp etiketi revoke; barkod mekanizması aynı ID.
- **Hata/test:** ölü/başka tenant kod, kopyalanan QR'nin tek başına giriş sağlamaması, malformed scan, offline stale; güvenli minimal yanıt, duplicate scan idempotency.

### M17. Kesim Operasyonları
- **İşlev:** Yetkili ve mevzuat/hayvan refahı kontrolleri belgeli operasyonun zaman, görev, başlangıç/tamamlanma/istisna ve kanıt kayıtları; fiziksel işlemi yönetmelik veya teknik talimat olarak tarif etmez.
- **Tablo/ilişki:** OperationRecord N:1 Animal ve FieldTask, 1:N OperationEvent, MediaAsset links; share durumları allocation üzerinden.
- **API:** OP01–OP04. **Roller/yetki:** FS yalnız assigned; FL/RM ve bağımsız doğrulayıcı OM; MR medya. Finans/vekalet gereklilikleri geçmeden kayıt başlatılmaz.
- **Akış/oto:** uygun kayıt, tam pay/vekalet, görev ve yetkili belge kontrolü → personel başlangıç olayını kaydeder → tamamlanma raporu → inceleme/kanıt; medya yükleme tek başına tamamlamaz.
- **Hata/test:** assignment revoked, inappropriate status, no evidence, duplicate start/complete, veri uyuşmazlığı, özel saha istisnası; durdurma ve yönetici incelemesi, iki olayın sıralaması.

### M18. Video ve Fotoğraf Yönetimi
- **İşlev:** Upload session, dosya hash/Telegram FileId metadata, işlem kuyruğu, inceleme, yayın; tek video birden çok share/asset/stage ile bağlantılı.
- **Tablo/ilişki:** MediaAsset (TelegramVideo/EvidenceDocument veya storage key), UploadSession, MediaTask/MediaShare/MediaAnimal/MediaStage/MediaContribution junction; Publication; ProcessJob.
- **API:** M01–M10. **Roller/yetki:** FS task'a yükler; MR inceleyip yayınlar, DR kendi approved linklerine; arşiv yetkisi tek başına donor görünümü değil.
- **Akış/oto:** scoped upload → byte/hash doğrulama → process/scan → task match → allocation snapshot → explicit share link draft → MR approve/publish → durable notification. Consent/mahremiyet incelemesi; hassas görüntüleri maskele/uygun değilse yayınlama.
- **Hata/test:** MIME/file corrupt, quota, eksik chunk, duplicate bot file, yanlış task, reassignment, failed transcode; retry resume; video bir defa saklanıp 7 payla link, owner dışı erişim 404.

### M19. Telegram Bot Entegrasyonu
- **İşlev:** Mevcut bot config/secret/identity doğrulaması; personel onboarding, görev/hatırlatma/operasyon/medya yönetici bildirimleri, webhook inbox + API adapter.
- **Tablo/ilişki:** TelegramSettings (mevcut), ActorLink/TelegramUpdateInbox/TelegramFileRef, Notification/DeliveryAttempt, outbox.
- **API:** TG01–TG05, N01–N05. **Roller/yetki:** TA bot ayarı, OM/RM görev, FS linked chat; bot alıcısını yalnız verified link belirler.
- **Akış/oto:** per-tenant bot → secure webhook → update dedupe → komut handler → verified actor/task → event; outbox send adapter, failed retry. Chat otomatik CRM olabilir ama field access verilmez.
- **Hata/test:** invalid webhook authenticity, wrong bot, duplicate update, bot revoked/offline, provider 429/timeout, no consent/active link; her iş durumu loglanır, sahte gönderildi yok.

### M20. Telegram Mini App
- **İşlev:** Personel ana ekranı, görev listesi/geçmiş, QR tarama, hayvan/pay minimal sorgu, operasyon olay kaydı, video/foto, su kuyusu aşaması, amaçla sınırlı GPS kaydı, offline.
- **Tablo/ilişki:** StaffIdentity, ActorLink, MiniAppSession, SyncOperation, FieldTask, LocationCapture, UploadSession.
- **API:** TG03–TG04, T/QR/OP/M/W/ SY. **Roller/yetki:** linked FS/FL/RM scope; Telegram initData tek başına görev yetkisi değildir.
- **Akış/oto:** signed initData server verify → linked actor short-lived session → görev fetch → local queue actions + server version → sync; attachment resume, timezone/GPS izin kontrolü; dashboard durumları gerçek server.
- **Hata/test:** expired initData, stolen/revoked session, offline duplicate, stale version, cihaz izin yok, upload kopması, GPS yok/yanlış; task access recheck; server ack olmadan başarılı gösterme.

### M21. Bağışçı Takip Portalı
- **İşlev:** Kendi bağışları, ödeme/vekâlet durumu, pay/proje timeline, onaylı kanıt/teslim belgesi. Mevcut MemberPortal'a link, üye dışı için doğrulanmış erişim.
- **Tablo/ilişki:** DonorAccess → Donor, CampaignOrder/Share/WaterContribution, MediaPublication/links; MemberId doğrulanmış eşleştirme.
- **API:** DP01–DP05. **Roller/yetki:** DR sadece own DonorId; diğer kişiler, bankacılık, saha konumu ve kişisel veri gösterilmez.
- **Akış/oto:** hesap/tek kullanımlık erişim doğrulama → tenant donor session → approved read projection → expire/revoke; ilgili bağışçının bildirim kanalı izinleri.
- **Hata/test:** aynı isim, başka donor/id/code, revoked link, share cancel, shared video ACL, yayımlanmamış media; bir bağışçı N pay görür ama diğer pay sahiplerini görmez.

### M22. Su Kuyusu Proje Yönetimi
- **İşlev:** Mevcut ProjectEvent üzerine su kuyusu türü, lokasyon/plan, funding target, yetkili proje kabul, bütçe/kanıt; faaliyet ilerleme önerileri.
- **Tablo/ilişki:** ProjectEvent 1:0..1 WaterProject; WaterProject 1:N WaterStage/Contribution; site, Campaign, ERP expense/cashflow.
- **API:** W01–W04, W13. **Roller/yetki:** OM/RM proje; TA bütçe/teslim onayı, FM mali; DR kendi katkısı.
- **Akış/oto:** draft → yayın → confirmed contributions → funded → yetkili saha plan onayı → milestones; bütçe ve toplanan fon ayrı.
- **Hata/test:** geçersiz region, kapanışta pending fon/açık evre, gerçek bütçe aşımı, aynı proje çok donor; foreign source/destination ayrımı.

### M23. Su Kuyusu Hisse Yönetimi
- **İşlev:** Sabit bedelli pay veya esnek katkı, fon tahsisi, proje kapasite/target, haklı iade; hayvan payından bağımsız.
- **Tablo/ilişki:** CampaignOrderLine 1:N WaterContribution; N:1 WaterProject; PaymentAllocation, FinancialEvent; allocation amount/currency snapshot.
- **API:** W05–W07 + O01–O07. **Roller/yetki:** FM/OM, DR kendi katkısı.
- **Akış/oto:** ürün fiyatı/sipariş → confirmed payment → contribution approved → net funding/progress; kısıtlı bağış proje dışına aktarılamaz, excess policy manuel.
- **Hata/test:** iki donor aynı projeyi fonlar, bir donor N contribution, kısmi ödeme, kapasite aşıldı, iade; duplicate confirmation geliri katlamaz.

### M24. Proje Aşamaları ve Teslimat
- **İşlev:** Water stage template, bağımlılıklar, görev ve belge, teslim onayı, bakım/izleme; gelecekte farklı yardım projeleri için ortak milestone motoru.
- **Tablo/ilişki:** WaterStage 1:N StageEvent/StageDependency; FieldTask hedef; MediaStage, ProjectDelivery, ERP EvidenceDocument.
- **API:** W08–W13. **Roller/yetki:** RM/FS assigned, OM/TA bağımsız teslim reviewer; DR readonly published.
- **Akış/oto:** hazırlık→saha yürütme→uzman kontrol/kanıt→teslim→kapanış; stage tamamlandığında sonraki bağımlılıklar değerlendirilir; otomatik onay yok.
- **Hata/test:** evre bağımlılığı eksik, kontrol/kanıt yok, teslim tekrar, yanlış proje, offline report; görev ve review bağımsızlığı.

### M25. Bildirim Yönetimi
- **İşlev:** Şablon, olay tetikleyicisi, kanal/izin, queue/outbox, retry, idempotency, teslimat kanıtı, hatırlatma, dead-letter.
- **Tablo/ilişki:** NotificationTemplate, Notification, DeliveryAttempt, Outbox, ActorLink, Donor/PrivacyEvent.
- **API:** N01–N05. **Roller/yetki:** TA/OM şablon/operasyon, FM mali bildirim, AU read, FS ve DR kendi.
- **Akış/oto:** domain event → notification dedupe key → gerçek kanal adapter → provider sonucu, retry/backoff; yayın/izin ve recipient runtime doğrulaması. UI toast ayrı.
- **Hata/test:** iptal edilen consent, provider rate limit, tekrarlanan event, invalid template/PII; bir state transition tek notification, failed replay sonrası double-send kontrolü.

### M26. Raporlama ve İstatistikler
- **İşlev:** Kampanya fonu, paid/eligible/allocated/complete, kapasite, görev/medya SLA, ülke/region, su kuyusu fon/teslim, donor bazlı export.
- **Tablo/ilişki:** mevcut kaynaklardan projection, ReportJob ve ReportSnapshot (gerekirse); ledger/cashflow doğrulanmış, share count distinct.
- **API:** R01–R04. **Roller/yetki:** TA/OM/RM scope, FM mali; AU readonly, DR own summary. PA global agregat izni ayrıdır.
- **Akış/oto:** event projection → reconciliation check → read/paginated CSV → export audit; geciken veri freshness/time, eski kayıtlar ayrı.
- **Hata/test:** currency/funding mismatch, double-count share/media joins, period filters, tenant/region boundaries, CSV formula injection guard, load 5.000/50.000 pay.

### M27. Denetim ve İşlem Geçmişi
- **İşlev:** Kritik komut/karar/izin/atama/medya erişim/payout ve ters kayıt audit; immutable olay geçmişi, correlation, actor, reason; tenant audit UI.
- **Tablo/ilişki:** AuditLogEntry mevcut (ActorUserId/tenant), AuditDetail/StateEvent ve outbox/inbox; FK actor/scope, entity version.
- **API:** AU01–AU03. **Roller/yetki:** AU/TA salt okunur kapsam; hiçbir rol geçmişi sessizce düzenleyemez; export ayrı izin.
- **Akış/oto:** başarılı transaction içinde audit append → outbox/trace; başarısız giriş/validation güvenlik logunda PII maskeli; saklama/imha politika; düzenleme düzeltici olay olarak eklenir.
- **Hata/test:** actor/tenant yok, audit hatası transaction rollback, log gizli token/PII içermemeli, çapraz tenant query, değiştirilmeye çalışılan geçmiş, failed/retried command; correlation trail eksiksiz.

## 6. Telegram ve düşük bağlantı koşulları

### 6.1. Sunucu entegrasyonu

Mevcut TelegramService token şifreleme ve initData doğrulamasını kullanır. Bot, tenant başına kimliklidir. Aynı botun iki dernekte kullanımı mevcut benzersiz BotId ile engellenir; seçim tenant slug üzerinden ancak signed identity/bot doğrulandığında güvenilir hale gelir. Secret hiçbir UI, URL, telemetry veya export'a yazılmaz. Key ring server tarafında güvenli kalıcı yönetilir. Gerçek bot menüsü HTTPS gerektirir; canlı domain/webhook/sağlayıcı ayarı dağıtım kapısı.

Webhook: TG01, per-bot secret/authenticity kontrolü, update id dedupe, işlem bilgileri inbox'a kısa süreli kayıt; hızlı ACK, arka plan işleyici. Telegram komut ve attachment eventleri mevcut genel CRM inbox'ına da düşebilir; doğrulanmış task context yoksa **unassigned intake** → insan eşleştirme, hiçbir pay otomatik yayımlanmaz. Native Telegram FileId/file unique id bot kapsamı içinde kaydedilir; Mini App direct upload'da bunlar nullable, server upload id ve sha kullanılır. Provider ile kimlikler birbirinin yerine geçmez.

Mini App auth: Telegram initData signed + tazelik; linked aktif personel → kısa süreli scope token, token bot/tenant/actor/session/audience bound; yetki değişimi sync başında ve her command'da kontrol. Bot kimliği aynı zamanda chat id değil; her kanal adresi doğrulanır. Kullanıcı adı kimlik anahtarı değil. Açık rıza/personal data policy ve notice mevcut KVKK modülüyle ilişkilendirilir. Gerçek bildirim kanalı izni ve alıcı doğrulanır.

### 6.2. Mobil / offline sınırı

- UI lokal cache (IndexedDB gibi) minimum görev özeti, public code, kendi queued operation, küçük attachment queue. Donor adları, telefonlar, ödeme bilgileri, erişim secret ve bot token offline tutulmaz. Kısa süreli local veri, cihaz logout/revocation ile silme; cihaz ele geçirilmesinde minimum etki.
- Offline sadece izinli kayıtlar: önceden alınmış görev için not/kanıt/operation event taslağı ve izinli GPS capture. Onay, ödeme, tahsis, başka personele görev ve kullanıcı/rol değiştirme **online**; kritik durum geçişi server ack olmadan kesinleşmez. "Kaydedildi" ile "cihazda bekliyor" durumları farklı.
- Offline kuyruğu: clientOperationId UUID, taskId, expectedVersion, occurredAt/device time, payload, attachment refs; sync sırasında tenant/actor yeniden doğrulanır. Aynı UUID aynı request hash → aynı result, farklı payload → 409. Farklı cihazda aynı olay → domain idempotency/state check.
- Sync cursor per principal+scope; version/updated timestamp, revoked scope tombstone; server kaynak doğruluğu. 409 conflict durumunda cihaz otomatik üzerine yazmaz; latest state + conflict reason, yönetici inceleme/yeniden işleme. Outbox API call retry ile duplicate side effects olmaz.
- Resumable attachment upload: scoped uploadSession, max bytes/chunks, server storage quota, content hash, checksum, partial upload timeout. Büyük offline video yerel cihaz kotasını aşarsa kullanıcı uyarılır; Telegram webview/OS'nin background storage ve kamera davranışları cihaz testleriyle doğrulanacak. Offline “veri asla kaybolmaz” garantisi verilemez, bekleyenler/export ve tekrar yükleme desteklenir.
- GPS yalnız görev için ihtiyaç varsa kullanıcı izinli capture, timestamp+accuracy/source; gizli sürekli takip veya kesin konum donor portalında yok. GPS alınamadığında manual evidence exception, gerçekte olmayan koordinat üretilmez.

### 6.3. Medya worker

Saha gönderisi → UploadSession / Telegram intake → sağlayıcı file ref → MediaAsset (sha, storage, mime, size) → iş kuyruğu. Önce virüs/format doğrulaması, transcode/thumbnail için bounded worker, CPU/storage quota. İş başarısızsa Failed + retry ve yönetici uyarısı. Dosya fiziksel olarak bir defa saklanır, link tabloları paylaşım kapsamını yönetir. Task target ve olay zamanındaki allocation snapshot'tan uygun share link taslağı üret; tekrar atama yüzünden eski video yanlış kişiye gitmez. Publication ayrı yetkilidir; mahremiyet/çocuk/yararlanıcı görüntüleri izin ve gereklilik kontrolünden geçer. İzin yoksa erişim verilmez veya uygun redaksiyon uygulanır.

## 7. İşlem tutarlılığı, dayanıklılık ve raporlama

- TenantEntity + composite FK + unique + optimistic concurrency revision, kritik slot/finance için serializable/transaction. PostgreSQL migration ve gerçek engine doğrulaması gerekir.
- Domain command input validation önce; transaction içinde finans/slot state + audit + outbox; dış HTTP/medya işleme transaction dışında.
- Outbox claim/lease, backoff, max retry, dead-letter yönetici ekranı, attempt history; aynı event id handler inbox unique. Worker restart güvenli. Exactly-once dağıtım vaadi yok; en az bir teslim, idempotent işleme ve provider sonucu belirsizlikte reconciliation.
- Her read model kaynak event/aggregate version'ını taşır, finansal rakamlar doğrulanmış hareketlerden, kapasite occupied slot sayısından; join tekrarları distinct. Snapshot ile kaynak karşılaştırma. Raporlarda "bekleyen / doğrulanmış / eski" ayrımı.
- İşlemler sırasında uygulama DB clock UTC, source timezone ve device timestamp ayrı. Bot secret/parola, kişisel veri, hassas file URL log'a yazılmaz. Kayıt retention politikası tenant ve hukuki dayanakla, mali/denetim kayıtları silinmez; gerekli düzeltmeler audit.
- Production: secret rotasyonu, HTTPS, CSP, antiforgery, API throttle, rate limits, file scan, backup/restore, monitoring, tenant quota. Platform admin impersonation audit açık, gereksiz medya erişimi yok. UAT saha koşulları ve erişilebilir mobil form tasarımı.

## 8. Tasarım kabul kapısı

Finans/vekâlet/slot doğruluğu, saha kullanıcısı ACL, Telegram signed identity, shared media publication, çoklu bağışçı proje finansmanı ve tenant izolasyonu zorunlu. Yukarıdaki 27 modülün hiçbirisi yalnız UI ile tamamlanmış kabul edilmez. API/DB/servis/test teslimleri [DEVELOPMENT-PLAN.md](DEVELOPMENT-PLAN.md)'de.

### Mevcut ERP bileşenlerine entegrasyon

Kampanya, ekip, proje, Telegram ayarları, üye portalı ve yönetici özet ekranları kendi uygulama servislerini çağırır. Saha görev durumları, su kuyusu aşamaları ve kanıt incelemesi aynı görev sicilini kullanır. Bot gönderimleri veritabanında olay olarak kuyruğa alınır. Telegram alımı, belirsiz yanıt, reddedilen deneme ve operatörün durdurduğu gönderim ayrı izlenir.

Mini App, kimliğe ve derneğe göre ayrılmış komut kuyruğu ile IndexedDB medya kuyruğu kullanır. Service worker statik uygulama dosyalarını ve resmi Telegram JavaScript SDK’sını saklar. Saha API yanıtları bu önbelleğe yazılmaz. Saha medya worker’ı dosyanın özetini doğrular, ffmpeg ile özel bir kopya üretir ve incelenebilir duruma geçirir. Gizlilik onayı ve yayın için ayrı yetkili işlemleri gereklidir. Dış bağışçı erişimi belgeli davet, kişi bilgilerinin güncel sürümü ve süreli oturumla sınırlandırılır.

### Doğrudan kurban bağışının kampanya ve sahayla ilişkisi · 29 Aralık 2026

**Tek sicil ve yetki.** Yönetici kapsamı `PermissionPolicy.ScopeAsync` ile aktif derneğe, etkin kullanıcıya ve yetki alanına göre doğrulanır. Finans ve saha bağlantısında hem finans izni hem de ilgili operasyon ve bölge erişimi gerekir. Üye hesabı `MemberAccount` ile dernek, kullanıcı, üyelik ve rol üzerinden bulunur. İsim, telefon ve e-posta yetki kanıtı olarak kullanılmaz. Üye dışı kod, dernek, açık erişim talebi, doğrulanmış iletişim sürümü ve süreli oturumla sınırlıdır. Portalda aynı bağışa erişimi sağlayan iki ayrı ad araması bulunmaz.

**Belge ile grup arasındaki bağ.** `QurbaniSplit` kuruş hesabını belge üzerinde bir kez tanımlar. `QurbaniGroupingView` grupları, bekleyen payları, tekil etkin tahsilatı, sipariş durumunu ve inceleme nedenlerini taşır. `QurbaniIssue` geçersiz veya çakışmalı kayıtları ayırır. `QurbaniGroupsPanel` aynı veri kümesini kullanır. Genel bakışın ve uzun süren okuma işlemlerinin veritabanı ömrü ekran geçişlerinden ayrılır.

**Sahaya bağlantı.** `QurbaniFieldService.PreviewAsync` seçilen belgeden başlayarak ortak grupları ve grubun diğer belgelerini dolaşır. Aynı belge ve grup bir kez ziyaret edilir. Bağlı kümenin tamamı gruplanmış, aynı kapsamda, muhasebe ve sicil bağı doğrulanmış olmalıdır. Açık kampanyaların onaylı fiyatı, kural sürümü, bölge, tür ve kapasitesiyle uyuşan seçenekler sunulur. `LinkAsync` yetkiyi ve önizlemedeki sürümleri yeniden denetler. Her belge için ayrı sipariş, rezervasyon ve mevcut ödeme bağlantısı tek seri hale getirilebilir işlemde kaydedilir. Mevcut tahsilat, yevmiye ve makbuz korunur. İşlem olayı aynı işlemde outbox kaydına yazılır. Vekâlet, plan onayı ve fiziksel saha işlemi bu komutun dışında kalır.

**Mali hareket eşleştirmesi.** `Finance.cs` içindeki `DonationMovement.MatchRule` hem `CashflowEntry.DonationIndex` tarafından bellekte hem de `QurbaniIssue` tarafından EF sorgusunda kullanılır. Onaylı doğrudan bağışlarda aynı derneğe ait hareketler durum ve kanıt süzgeçlerinden önce sayılır. Tek hareketin tutarı, para birimi, yönü, kategorisi, varsa üyesi, hesap kimliği ve referansı karşılaştırılır. Sunucu ayrıca hesap para biriminin hareketle uyumunu denetler. Finans hesabı ve kanıt aynı derneğe ait olmalıdır. `LinkAsync` güncel durumu kendi işlemi içinde yeniden okur. Çelişkide bütün bağlı belgeler için aktarım durur ve mali geçmiş korunur.

**Plan, saha ve mahremiyet.** `ShareLifecycle` sipariş satırında kesinleşmiş ödeme, bekleyen iade, ürün, kural sürümü ve kapasiteyi, hisse düzeyinde etkin vekâlet ve süreyi kontrol eder. `CampaignAllocationService` doğrudan belgenin sıra numarasıyla siparişin hisse numarasını eşleştirir. Onaylı küpe ve boş yerleri ürün ile kapasiteye göre seçer. Bir grup kısmen yerleştirilemez. Başka etkin taslakta tutulan veya kesinleşen yerler yeniden kullanılamaz. Sürümler değişirse yeniden kontrolde etkilenen grubun tamamı ayrılır. Ayrı onay ve kesinleştirme sonrasında `FieldTaskService` aynı hedef için ikinci görev açmaz.

Bağışçı, yönetici ve saha listeleri aynı kesinleşmiş plan ve sıra ilişkisini kullanır. `FieldMediaService` onaylı görev, yetkili personel, dosya türü, boyut, özet ve mahremiyet kararlarını denetler. `DonorActivityService` yalnız ilgili kişinin kendi sipariş ve hisselerine yayımlanan kanıt kimliklerini verir. İndirme sırasında yetki yeniden sorgulanır. Görev onayı kendi başına bir medya yayını veya dış bildirim oluşturmaz.

**Tekrar ve hata.** `CommandTransaction` yalnız aynı komut kimliği ve içeriği yeniden doğrulanabilen, etkisi veritabanı içinde kalan komutları kilitlenme, benzersizlik veya eşzamanlı güncelleme yarışında en fazla üç denemeyle yürütür. Farklı içerikli tekrar reddedilir. İletişim izni değişikliği veya erişim iptali, bekleyen bağışçı kodu ve oturumunun sonraki kullanımını durdurur. Mobil istemcide sunucu kabulü olmadan kesinleşmiş başarı gösterilmez.
