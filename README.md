# DernekOtomasyonu — Dernek / Vakıf Otomasyonu

.NET 11 + Blazor Server (Interactive) + EF Core. Arayüz, `sample/` altındaki React prototipinin
tüm modüllerini **ortak Material tasarım sistemi** dilinde yeniden uygular:
renkli app toolbar, navigation drawer, elevation kartlar, filled textfield'lar,
grid’ler ve ortalanmış diyaloglar.
Tüm görsel bileşenler `Dernek.Client/Components/Shared/` altındadır; aynı bileşen
üç portalda da kullanılır (tekrar kod yok).

## Üç parça / üç ayrı giriş

| Parça | Rol (`UserRole`) | Giriş | URL |
|---|---|---|---|
| Platform Admin (SaaS süper admini) | `PlatformAdmin` | `/admin/login` | `/admin` (+ associations / movements / automation / donors / donations) |
| Dernek Yönetimi (Merchant / Tenant Admin) | `TenantAdmin` | `/association/login` | `/association`, `/association/modules/{slug}` (18 operasyon modülü + Ayarlar) |
| Üye Portalı (User) | `Member` | `/member/login` | `/member` (+ sacrifices-projects / payments / profile) |

Ana sayfa `/` altında açılır. Platform istatistikleri yalnız etkin platform yöneticisine gösterilir.
Admin, bir kiracının paneline cookie claim'iyle *impersonation* yapabilir
("Panele Geç" → dernek panelinde "Admin Paneline Dön" butonu görünür).

### Yerel örnek hesaplar

İzole bir geliştirme veritabanında `Development` ve `Database:Seed=true` ile ilk kurulumu yapın. Yerel makinede `localhost` veya `127.0.0.1` üzerinden üç portalın giriş sayfasında **Demo hesabı** seçeneği görünür. Bu seçenek sadece yeni geliştirme verisiyle oluşturulmuş, ilgili role ayrılmış örnek kaydı açar. Ortak parola yoktur. Parola alanı gerçek kullanıcı girişi için boş bırakılır.

Önceki örnek veritabanları kendiliğinden güncellenmez. Mevcut veriyi koruyun. Örnek hesapla yeni prova için ayrı bir geliştirme veritabanı kullanın. Üretimde ve diğer geliştirme dışı ortamlarda uygulama eski veya yeni örnek hesaplarla başlatılamaz.

## Projeler

```
src/
  Dernek.Common/                  Enum'lar, Türkçe DisplayNames, AppRoutes/Claims,
                                  ErpLogic (döviz, aidat uyumu, kampanya, validasyon),
                                  ModuleCatalog (sample modulesNav portu), PasswordHasher
  Dernek.Domain/                  Entity'ler (Tenant, AppUser, Member, Donation,
                                  Qurbani, CashAid, Campaign, Ledger, Crm, Hr ...)
  Dernek.Data/                    DernekDbContext (multitenant query filter),
                                  EF konfigürasyonları, TenantContext, seed (sample JSON)
  Dernek.Business/                Auth, Admin, Member, Finance, Aid, Project,
                                  Digital/Enterprise, MemberPortal servisleri + DTO'lar
  Dernek.Client/                  Blazor bileşenleri: Shared (Ui*), Layout
                                  (PortalShell, PublicHeader), Admin/TenantPortal/Member
                                  portalları, Pages (Landing + login + portal rotaları)
  Dernek.Persistence.PostgreSql/  Npgsql provider + kendi migration seti + design-time factory
  Dernek.Web/                     Host: Program.cs (cookie auth endpoint'leri, tenant middleware),
                                  App/Routes, appsettings
tests/Dernek.Tests/               ErpLogic + tenant izolasyonu + servis akış testleri (32 test)
sample/                           Orijinal React prototipi (referans; seed verisi buradan portlandı)
```

Katman yönü: `Common ← Domain ← Data ← Business ← Client`, `Web` hepsini host eder.

## Multitenant mimari

- Tek veritabanı, satır bazlı izolasyon: her tenant entity'sinde `TenantId`.
- EF Core **global query filter**: `TenantId == aktif kiracı` (veya PlatformAdmin ise hepsi).
  Filtre, akan `TenantContext` değerini her sorguda okur; tenant değişiminde (impersonation dahil) doğru çalışır.
- Kiracı çözümleme sırası: cookie claim (`tenant_id` / impersonation) → subdomain (`{slug}.host`) → `X-Tenant-Slug` header.
- Auth sorguları bilinçli olarak `IgnoreQueryFilters()` kullanır (henüz kiracı seçilmeden login).
- Admin'in "küresel hareketler"i ayrı tablo değildir; tüm kiracıların nakit defterinden türetilir.

## Veritabanı: PostgreSQL

Uygulama yalnız PostgreSQL kullanır. Tek veritabanında tenant satır izolasyonu korunur.
EF Core enumları İngilizce string olarak, parasal değerleri `decimal(18,2)` olarak saklar.

`src/Dernek.Web/appsettings.json`:

```json
"Database": { "AutoMigrate": false, "Seed": false },
"ConnectionStrings": {
  "PostgreSql": "Host=localhost;Port=5432;Database=dernek;Username=postgres"
}
```

Development ortamında otomatik migration ve örnek veri varsayılan olarak açıktır. Production ortamında bunlar varsayılan olarak kapalıdır; demo veri yükleme kabul edilmez. Üretim uygulaması veritabanı bağlantısı veya migration zinciri eksikse başlamaz. Canlı bağlantı bilgileri ortam değişkeni `ConnectionStrings__PostgreSql` ile yapılandırılabilir; EF komutları da aynı ayarı okur (`DERNEK_PG_CONNECTION` önceliklidir).
Migration uygulamak veya üretmek için:

```bash
dotnet ef database update --project src/Dernek.Persistence.PostgreSql --startup-project src/Dernek.Persistence.PostgreSql --context DernekDbContext
dotnet ef migrations add <Ad> --project src/Dernek.Persistence.PostgreSql --startup-project src/Dernek.Persistence.PostgreSql --context DernekDbContext
```

`InitialCreate` ve `EnglishEnumValues` migration'ları mevcut PostgreSQL geçmişinde korunur.
Gerçek PostgreSQL kabul testi için yalnız yeni ve boş, adı `dernek_codex_test_` ile başlayan test veritabanını `DERNEK_TEST_POSTGRESQL` ortam değişkeninde belirtin.

## Çalıştırma

Ön koşul: .NET 11 SDK + PostgreSQL (erişilebilir bir `dernek` veritabanı).

```bash
createdb dernek            # yoksa; uygulama migration + seed'i kendisi yapar
dotnet run --project src/Dernek.Web
# http://localhost:5016
```

Testler:

```bash
dotnet test Dernek.slnx
```

## Ortak UI bileşenleri (tekrar yok)

`UiButton`, `UiTextField`, `UiSelect`, `UiCheckbox`, `UiSwitch`,
`UiSegmented`, `UiCard`, `UiGrid<T>` (sıralama, arama, seçim, sayfalama, CSV ve satır yoğunluğu),
`UiDialog` , `ConfirmDialog`, `UiDrawer`, `UiProgress`,
`StatusBadge`, `KpiCard`, `PageHeader`, `Avatar`, `UiAlert`, `UiIcon`,
`PortalShell` (toolbar + drawer + mobil tab bar), `PublicHeader`, `QrCard`,
`QurbaniMediaDialog`, `ContributeDialog`, `ActionDialog` (bağış/kurban/nakdi yardım/üye).

## Notlar

- Giriş, çıkış ve dernek oturumu değiştirme işlemleri POST ve form doğrulama belirteci gerektirir. Genel çıkış yolu `POST /auth/logout` olarak kullanılmalıdır. Eski GET bağlantısı oturumu sonlandırmaz.
- Kullanıcı rolü, etkinlik ve dernek yetkisi kimlik doğrulama çerezi işlenirken tekrar okunur. Geliştirme dışı ortamlarda güvenli oturum çerezi için HTTPS gereklidir.
- `GET /health/ready` veritabanına ve gerekli etkin yönetici kayıtlarına erişilebiliyorsa 204, aksi halde 503 döner. Bu uç harici sağlayıcıların, gerçek ödeme tesliminin veya pilot kabulün doğrulandığı anlamına gelmez.
- Saha medyası işleme sunucusunda FFmpeg, yazılabilir özel `/tmp/codex` ve yeterli disk kapasitesi gerekir. Dağıtımlar arasında ASP.NET Core Data Protection anahtarlarının korunduğunu doğrulayın. Üretime geçiş kontrolleri [geliştirme planında](docs/aid-operations/DEVELOPMENT-PLAN.md) yer alır.
- Yazı boyutu ayarı (16/18/20px) ve koyu tema `localStorage`'da saklanır (`dernek.js`).
