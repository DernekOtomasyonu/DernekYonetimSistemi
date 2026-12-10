# HAYIR360 — Mevcut ERP Analizi

**Sürüm:** 1.0 · **Durum:** Tasarım / geliştirme öncesi · **İnceleme:** 11.12.2026 (Türkiye saati)

> Bu doküman mevcut DernekOtomasyonu/Dernek çözümünün kaynak kodu incelemesine dayanır. Uygulama kodu, migration, mevcut veri ve çalışan servisler değiştirilmemiştir. HAYIR360 henüz geliştirilmemiştir. Bu dokümanda “mevcut” kaynak kodunda gözlenen davranış, “önerilen” sonraki aşama tasarımıdır. README'deki bazı sayı ve açıklamalar eski olduğundan kaynak kodu esas alınmıştır. Canlı DB'ye, gerçek bağışçı kayıtlarına ve üretim altyapısına denetim yapılmamıştır.

## 1. Yönetici özeti

ERP, bir ASP.NET Core **modüler monolit** olarak konumlandırılmıştır. Dernek, platform yönetimi ve üye portallarını tek host, ortak servis katmanı ve tenant bazlı veritabanı üzerinden sunar. HAYIR360'ın ayrı bir ERP veya mikroservis yığını olması gerekmiyor. Finans, bağışçı, kampanya, proje, ekip, arşiv, CRM, Telegram ayarları ve yetki altyapısı yeniden kullanılmalı; eksik operasyonel bağlar ayrı bir yardım organizasyonu alanında kurulmalı.

En önemli fark: bugünkü kurban kaydı, tek bağışçı adı ve toplam hisse adedine sahip bir özet kayıttır. Bir hayvanın ayrı bağışçılara ait hisselerden oluşması, hisse başına vekâlet, operasyon grubu, saha görevi, paylaşılabilir kanıt ve çok bağışçılı su kuyusu finansmanı henüz ilişkisel/işlemsel biçimde modellenmemiştir. Bunların yeniden tasarlanması gereklidir; mevcut mali kayıtlar ikinci kez oluşturulmamalıdır.

**Tasarım kararı:** Yeni bir üst modül: HAYIR360. ERP'nin mevcut domain ve servisleri ortak kaynak, HAYIR360 ise operasyonel orkestrasyon ve uzmanlaşmış alt kayıtların sahibi. Mevcut kurban özeti geçiş sürecinde korunur.

## 2. Mevcut çözüm ve backend

| Proje | Teknoloji / sorumluluk | HAYIR360 kullanımı |
|---|---|---|
| Dernek.Common | C#, net11.0; enumlar, DisplayNames, AppRoutes, ModuleCatalog, SettingsCatalog, ErpLogic, PasswordHasher | Yeni İngilizce enumlar/Türkçe açıklamalar, ortak yardımcılar ve menü |
| Dernek.Domain | Entity modelleri; Common'a bağlı | HAYIR360 entity'leri ve ilişkiler; mevcut ana kayıtları yeniden kullan |
| Dernek.Data | EF Core 10.0.0, relational, DbContext, konfigürasyon, tenant context, seed | Paylaşılan transaction, FK/index ve tenant sınırı |
| Dernek.Business | Scoped servisler, DTO'lar, EF Core relational, HtmlSanitizer 9.2.1039, ASP.NET DataProtection | Yeni uygulama servisleri; mevcut servis akışlarının güvenli kullanımı |
| Dernek.Client | Razor Class Library, Blazor Components Web 11.0.0, ASP.NET Core framework | Mevcut portal ve ortak bileşenler |
| Dernek.Persistence.PostgreSql | Npgsql.EntityFrameworkCore.PostgreSQL 10.0.0, migration/design-time factory | Varsayılan DB ve migration |
| Dernek.Persistence.SqlServer | Microsoft.EntityFrameworkCore.SqlServer 10.0.0, ayrı migration/design-time factory | Aynı modelin ikinci sağlayıcısı |
| Dernek.Web | ASP.NET Core (.NET 11) Web host; cookie auth, InteractiveServer, minimal HTTP uçları | API, Mini App, worker host ve deployment |
| Dernek.Tests | xUnit 2.9.3, EF SQLite 10.0.0, TestRenderer, Coverlet | Var olan test altyapısı + iki gerçek provider entegrasyon testleri |

Bağımlılık yönü: Common ← Domain ← Data ← Business ← Client; Web bütün katmanları birleştirir. Provider projeleri Data'yı uygular. DI kaydı `src/Dernek.Business/ServiceCollectionExtensions.cs` ve host yapılandırması `src/Dernek.Web/Program.cs`. Business çoğunlukla doğrudan EF DbContext ile çalışır; repository veya CQRS çatısı zorunlu değildir. `FinanceService` hem interface hem somut sınıf olarak kayıtlıdır ve Aid/Project servisleri ortak bağış metodunu kullanır. Dış servisler için ayrı mikroservise geçiş bu aşamada önerilmez.

**Üretim olgunluğu:** Projelerin hedef framework'ü .NET 11, EF/provider paketleri 10.0.0 olarak kaynakta görülüyor. Üretimde hedef SDK'nın destek durumu, paket uyumluluğu, bağımlılık güvenlik güncellemeleri ve CI doğrulaması yayına çıkış kriteridir; bu inceleme güncel sürüm önerisi veya bağımlılık güvenlik taraması değildir.

## 3. Frontend

- `Dernek.Web/Components/App.razor`: InteractiveServer render mode, Blazor Web script, ortak CSS ve JS. `Routes.razor`: Router + AuthorizeRouteView.
- `Dernek.Client/Pages`: /admin, /association, /member ve login rotaları; /association/modules/{Slug} ve /association/settings/{Section} dinamik.
- `DernekPortal.razor`: slug switch'iyle modül bileşenlerini render eder; PortalShell menüsü ve erişim profili ile navigasyon. ModuleCatalog ve SettingsCatalog metin/icon/route kaynaklarıdır.
- `Components/Shared`: UiGrid<T>, UiGridSchema, GridCsv (arama/sıralama/filtre/sayfalama/CSV), UiCard, UiDialog, RecordFormDialog, UiTextField, UiSelect, UiSwitch, UiRichTextEditor, UiArticleView, UiAlert. Rich metin ArticleContent üzerinden normalize/sanitize; düz metin özetleri PlainText ile.
- `wwwroot/css/ui-material.css`, fonts.css ve JS: tema/ölçek, menü, toast, zengin editör, client-side dosya indirme. Yeni bir UI framework veya paralel tasarım kitabı oluşturulmayacak. Uzun metinlerde textarea değil mevcut rich editor; boolean form alanlarında UiSwitch.
- Blazor Server bileşenleri **server-side DI servislerini doğrudan çağırır**; genel bir JSON REST frontend bulunmaz. Bu mevcut ERP standardı web yönetimi için korunabilir. HAYIR360'ın Mini App / çevrimdışı saha istemcisi için merkezi API gereklidir; Blazor servis çağrıları ve API aynı uygulama komutlarını yürütmelidir. İkinci bir iş kuralı seti yok.
- `sample/` React prototipi referanstır, çalışan host değildir.
- `wwwroot/telegram/miniapp.html`: ayrı, küçük HTML/JS istemci; Telegram SDK ve yükleme ekranı. Bugün görev, QR tarama, saha kimliği veya offline sync yok.

## 4. Veritabanı

`DernekDbContext` tek modeli yönetir. Varsayılan PostgreSQL, alternatif SQL Server; iki provider için ayrı migration seti mevcut. Son kaynak migration'ları TelegramMiniApp; iki snapshot mevcut. Tüm tenant entity'leri `TenantEntity`: GUID Id, TenantId, Code, CreatedAtUtc, UpdatedAtUtc. Enumlar İngilizce string (64), decimal varsayılan 18,2. Global filter ve tenant/time index'leri konvansiyonla eklenir; belirli alanlar için unique index, status concurrency token ve sınırlı FK'ler bulunur.

| İş alanı | Mevcut tablolar / alanlar | Not |
|---|---|---|
| Kimlik | Tenants, Users, TenantAccessProfiles, Members, Donors, Branches | Donor.MemberId nullable, kimlik ve iletişim bilgileri, izinler; bağışçı ve kullanıcı aynı kavram değil |
| Mali | Donations, CashflowEntries, LedgerEntries, FinanceAccounts, PostingAccounts, AccountingPeriods, BankStatements, BankStatementLines | Donation.DonorId/ProjectId/CampaignId/QurbaniRecordId/MemberId; Cashflow.DonationId; Ledger.CashflowEntryId; onay, kanıt ve mutabakat |
| Organizasyon | Campaigns, ProjectEvents, QurbaniRecords, SocialAidTrackings, CashAids, InKindInventory, SustainablePrograms | Country/Region/Branch/Lead metinleri; operasyonel master ve FK zinciri eksik |
| Ekip ve CRM | OrganizationTeams, HrStaff, CrmContacts, ProductivityTasks | HrStaff.TeamId composite tenant FK; CRM TelegramUserId alanı; görev Assignee metin |
| Telegram/medya | TelegramSettings, TelegramVideos, EvidenceDocuments | Bot per tenant; video CRM linki ve byte[]; kanıt arşivi ayrı |
| Mevzuat | CollectionAuthorities, ExternalReceipts, ExternalReceiptLines, ComplianceRecords, PrivacyDocuments, PrivacyEvents, PrivacyRequests, RetentionRules, DisposalCases, RegulatoryForms, RegulatoryFormFields, GovernanceMeetings, GovernanceDecisions, RegisterBooks, RegisterEntries | Mevzuat hazırlık/kanıt süreçleri; resmî entegrasyonun yerine geçmez |
| İçerik ve altyapı | Articles, DigitalChannels, Integrations, AutomationRules, AuditLogs | Operasyonel event/outbox/notification delivery tablosu yok; AutomationRule global |

**Kritik veri ayrıntıları:** `Data/Configurations/Configurations.cs` ve `DernekDbContext.OnModelCreating` incelendi. Donor, Donation, Cashflow, Qurbani gibi ilişkilerin büyük kısmı Guid referans ve servis kontrolü; her birinde fiziksel composite FK bulunmuyor. Global filtre gerçekte tenant null iken tüm satırları açıyor (platform rolü doğrudan filtre koşulu değil); bu durum yeni HAYIR360 servislerinde kullanılmamalı. Tenant null → izinli global yönetim dışında reddet. Ayrıca CodeHelper mevcut global count tabanlı kod üretimi için sıkı eşzamanlı benzersizlik garantisi sunmuyor. Yeni kritik sıra/kapasitede DB unique ve transaction zorunlu.

Mevcut veriler: seeder demo verileri ve eski MKB/kurban kayıtları içeriyor; gerçek ödeme kanıtı bulunmayan kayıtlar yeni motor için doğrulanmış kabul edilmeyecek. Migration ve veri aktarım planı DATABASE.md'de.

## 5. Kullanıcı, rol ve yetki

`AuthService.cs`, `AppConstants.cs`, `PasswordHasher.cs`, `TenantContextInitializer.cs`, `AccessManagementService.cs`, `DernekPortal.razor`:

- UserRole: PlatformAdmin, TenantAdmin, Member. PBKDF2-SHA256 hash; kullanıcı aktif, tenant aktif; üye girişinde bağlı aktif Member kontrolü. Cookie DernekOtomasyonu.Auth, sekiz saat/sliding expiration, actor/tenant/member claim'leri.
- PlatformAdmin kendi tenant seçimini impersonation ile yapar; tenant seçili olmayan platform işlemleri ayrı yönetim kapsamındadır.
- TenantContextInitializer: impersonation > tenant claim > subdomain; HTTP middleware host/header'dan login aday slug'ını belirler. Yeni API'de header veya request body tenant otoritesi olmayacak.
- TenantAccessProfile: Finance, Accounting, Compliance, Privacy, Archive, Membership, AccessManagement boolean alanları. Mevcut profil yoksa eski yönetici erişimi korunur; EnsureConfiguredAsync sadece profil bulunan hesaplarda ek kontrol uygular. Bütün servisler aynı ayrıntıda yetki denetlemiyor.
- HrStaff/OrganizationTeam kullanıcının login rolüne bağlanmış bir saha kimliği değil; Telegram'dan gelen CRM kişisi de otomatik yetkili personel değildir.
- MemberPortalService MyQurbaniAsync eski kayıtlarda isimle de eşleştiriyor; yeni bağışçı portalı kesin DonorId/MemberId ve doğrulanmış erişim kullanmalı, isim eşleşmesi kullanılmamalı.
- HAYIR360: mevcut principal'ı yeniden kullan, alan izinlerine tenant + saha kapsamı + göreve atama + kayıt sahibi denetimleri ekle. ARCHITECTURE ve API dokümanları bu ayrımı tanımlar.

## 6. Mevcut API ve servis mimarisi

`Program.cs` minimal API / host endpoint envanteri:

| Yöntem | Rota | Davranış |
|---|---|---|
| POST | /auth/admin-login, /auth/association-login, /auth/member-login | HTML form, cookie, redirect |
| GET | /auth/logout | Oturum kapatma (mevcut yöntem) |
| POST | /auth/admin-enter-tenant/{tenantId}, /auth/exit-impersonation | Platform claim değişimi |
| GET | /telegram/{slug} | Etkin tenant botuna ait Mini App HTML |
| POST | /telegram/{slug}/upload | Signed initData + ham video gövdesi (MP4/WebM), CRM kayıt |
| GET | /association/telegram/videos/{videoId} | Yönetici, tenant claim, private video, range |
| GET | /association/team/photos/{staffId} | Yönetici, tenant claim, private fotoğraf |
| Framework | Blazor routing/static/SignalR circuit | UI ve interactive transport; özel operation API değil |

Genel versioned REST, OpenAPI sözleşmesi, field mobile API, webhooks veya JWT/token oturum mekanizmasına dair kaynakta ayrı uygulama tespit edilmedi. HAYIR360 API.md planlanan endpoint'leri mevcut uçlardan ayrı listeler. Login POST ve impersonation gibi bazı eski uçlar antiforgery kapalı; yeni cookie kullanan yazma uçlarında CSRF koruması gerekir. Rate limit mevcut /telegram upload için IP bazlıdır.

## 7. Dosya ve medya

| Mevcut özellik | Kaynak / sınır | Yeniden kullanım veya eksik |
|---|---|---|
| Personel fotoğrafı | TeamService; 2 MiB, JPEG/PNG/WebP içerik kontrolü; HrStaff.PhotoData/PhotoContentType | Profil fotoğrafı olarak aynen kullan; operasyon kanıtı değil |
| Belge arşivi | ComplianceService.AddEvidenceAsync; 5 MiB PDF/JPEG/PNG, SHA-256, metadata, DB byte[]; EvidenceArchive | Vekâlet belgesi, izin/teslim belgesi, muhasebe kanıtı için kullan |
| Telegram video | TelegramService.StoreVideoAsync; 50 MiB, MP4/WebM başlık kontrolü, SHA-256, tenant+TelegramUserId+SHA unique, byte[] | CRM girişini koru; büyük operasyon medya depolama ve task/share bağlantısı eksik |
| Kurban medya | QurbaniRecord.MediaTitle/Status/Duration/PhotoCount; SendQurbaniMediaAsync gerçek gönderim yoksa hata | Eski özet görünüm; gerçek medya teslim zinciri yeni component |
| Zengin metin | ArticleContent allowlist/marker, UiRichTextEditor | Uygun açıklamalarda kullan; medya dosyası değil |
| Altyapı | Range video GET, JS indirme, Blazor hub max message 256 KiB | Büyük dosya hub üzerinden taşınmamalı; doğrudan upload + arka plan işler |

Dosya başlık kontrolü tam dosya doğrulama/zararlı içerik taraması değildir. Video işleme, transcode, thumbnail, resumable upload, storage lifecycle, task/share medya ACL ve onaylı yayınlama yok. HAYIR360 gerektirir. Üretim depolama tercihleri DATABASE/ARCHITECTURE'da; mevcut dosyalar ikinci kez kopyalanmayacak.

## 8. Bildirim, mesajlaşma, otomasyon

- `UiAlert` ve toasts.js uygulama içi **anlık UI feedback**; kalıcı kullanıcı bildirimi değildir.
- TelegramService gerçek getMe/setChatMenuButton ve initData HMAC doğrulaması (30 dakika tazelik), token DataProtection ile koruma; bot id tenantlar arasında benzersiz. Bot webhook/sendMessage/görev hatırlatma/alıcı doğrulama ve gönderim retry yok. Mevcut upload, Telegram kimliğini CRM kişisiyle bağlar; operasyon atanmışlığı yok.
- `IntegrationItem` durum bilgisi; gerçek adapter kurulmadan ToggleIntegrationAsync bağlantı kurmaz. WhatsApp/SMS/e-posta/POS/banka canlı entegrasyonu kaynakta doğrulanmadı.
- AutomationRule global; AutomationService.RunAsync manuel sayaç/log, stok kuralında ProductivityTask üretimi. Hosted worker, durable scheduler, outbox/inbox, retry/dead-letter ve dedupe altyapısı mevcut değil.
- ProductivityTask genel görev; assignee isim metni ve Completed bool. Saha görevinin ayrı yaşam döngüsü, FK ve yetki zinciri gerekiyor.

## 9. Modüllerin haberleşmesi ve bağış akışı

Mevcut iletişim DI üzerinden senkron servis metodu ve ortak DbContext'tir. FinanceService.AddDonationCoreAsync, bir Donation ve ilişkili Pending CashflowEntry üretir; donor/campaign/project/qurbani ilişki alanları ve actor logu eklenir. AidService.AddQurbaniAsync tek özet QurbaniRecord ile aynı kayıt akışını kullanır. ProjectService.ContributeAsync/ForMemberAsync ve BoostCampaignAsync ortak finans core'u çağırır.

Onayda `ConfirmDonationAsync` belge/hesap/ref/kaynak ülke/işlem tarihi/kur ve açık mali dönem kontrolünü yapıp Serializable transaction içinde Donation/Cashflow durumunu Approved yapar, çift taraflı ledger ve donor/campaign/project toplamlarını günceller. Dönem kapanışı/ekstre gibi kontroller AccountingService'e dayanır. HAYIR360 hisse finansmanının tek otoritesi burası olmalı; “ödeme bildirildi” ≠ “onaylandı”. Aynı para için ek Donation veya Cashflow oluşturulmamalıdır.

TelegramService.StoreVideoAsync tenant ve doğrulanmış TelegramUserId ile CRM contact oluşturur/bulur, video kaydı ve audit ekler. Bir kullanıcı birden çok video gönderebilir; video-hisse, hayvan, saha görevi, su kuyusu evresi ilişkisi yok. Yeni model bu kayda referans verir ve genel/atanmış görev bağlamını ayrı tutar.

## 10. HAYIR360 entegrasyon boşluk matrisi

| İhtiyaç | Mevcut | Karar |
|---|---|---|
| Kampanya/bağışçı | Campaign, Donor, Member, MemberService, FinanceService | Koru; operasyonel kampanya/ürün uzantısı, üyelik dışı portal kimliği ekle |
| Tahsilat/fiş | Donation, CashflowEntry, LedgerEntry, AccountingService, EvidenceDocument | Koru; sipariş, kısmi fonlama, iptal/iade yaşam döngüsü ekle; finans ters kayıt sınırı |
| Kurban | QurbaniRecord (toplu hisse, durum) | Geçiş için uyumluluk, yeni hisse/animal/slot/vekalet modeli |
| Ülke/bölge | metin | Tenant operasyon master'ı, ISO referansları, legacy mapping |
| Fiyat | kampanya fixed/flexible tutarı | Tarihli versiyon ve sipariş snapshot fiyatları |
| Saha | HrStaff/Team/ProductivityTask | Kimlik/atama/operasyon scope uzantısı; personeli tekrar oluşturma |
| QR | QrCard (üyelik) | UI altyapısı; operasyon QR ayrı opaque kod ve ACL |
| Su kuyusu | ProjectEvent/SustainableProgram | ProjectEvent 1:1 uzantısı, fon payları, milestone/kanıt |
| Telegram | TelegramSettings/TelegramVideo/CRM | Ortak bot ve doğrulama, webhook/field session/dispatch ekle |
| Medya | DB byte[] ve kanıt arşivi | Ortak MediaAsset metadata, storage adapter, link/onay/işleme |
| Rapor ve audit | UiGrid/CSV/AuditLogs ve dashboard | Yeni operasyon read projections, audit detail/outbox |
| SaaS | Tenant, plan/status, tenant filter | Aktivasyon/limit ve saha erişimi, çapraz tenant FK, deny-default |

### Yayından önce çözülmesi gereken konular

1. Tenant null, actor ve nesne bazlı erişim; yeni API'nin fail-closed olması.
2. Gerçek PostgreSQL + SQL Server concurrency/unique/FK testleri; SQLite tek başına yeterli değil.
3. Finansal iade/ters kayıt, eşzamanlı ödeme ve kapasite, hatalı eski kayıtların karantinaya alınması.
4. Ortak medya privacy review, depolama, kayıt saklama/imha ve erişim kontrolü.
5. Canlı HTTPS host, bot ayarı, resmî gönderim/mesaj sağlayıcıları ve üretim KVKK/operasyon uygunluğu.
6. Demo hesap ve seed production'da kapalı; secret yönetimi, deployment ve yedekleme politikası doğrulanmalı.

## 11. Delil / kaynak haritası

- Proje yapısı: `Dernek.slnx`, `src/*/*.csproj`, `README.md` (eski bilgiler ayıklandı).
- Modül/route: `src/Dernek.Common/Logic/{ModuleCatalog,SettingsCatalog}.cs`, `src/Dernek.Client/Components/TenantPortal/DernekPortal.razor`, Pages, `src/Dernek.Web/Components/{App,Routes}.razor`.
- Model: `src/Dernek.Domain/Entities/`, `src/Dernek.Data/Persistence/DernekDbContext.cs`, Configurations, iki provider Migrations ve snapshot.
- İş akışları: `src/Dernek.Business/Services/{FinanceService,AidProjectService,MemberService,MemberPortalService,ComplianceService,AccountingService,TeamService,TelegramService,AccessManagementService,AdminService,DigitalEnterpriseService}.cs`.
- Güvenlik/medya: `src/Dernek.Web/Program.cs`, `src/Dernek.Client/Services/TenantContextInitializer.cs`, `src/Dernek.Common/Security/PasswordHasher.cs`, `wwwroot/telegram/miniapp.html`.
- Test: `tests/Dernek.Tests/{ErpLogicTests,ServiceFlowTests,TenantIsolationTests,MemberRegistrationUiTests}.cs`. Önceki çalışmada 61 test geçtiği raporlandı; bu analiz aşamasında test çalıştırılmadı ve sonuçlar yeniden doğrulanmış sayılmıyor.

**Sonuç:** HAYIR360 için ortak yardım organizasyonu motoruna sahip modüler monolit en düşük geçiş riskini sunar. Tasarım devamı: [ARCHITECTURE.md](ARCHITECTURE.md), [DATABASE.md](DATABASE.md), [API.md](API.md), [DEVELOPMENT-PLAN.md](DEVELOPMENT-PLAN.md).
