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

Landing sayfası `/` altında; istatistikler veritabanından canlı gelir.
Admin, bir kiracının paneline cookie claim'iyle *impersonation* yapabilir
("Panele Geç" → dernek panelinde "Admin Paneline Dön" butonu görünür).

### Demo hesapları (seed)

Parola hepsinde: `DernekOtomasyonu2026!` (production'da değiştirin)

- Platform Admin: `superadmin@dernekotomasyonu.org.tr`
- Dernek (DernekOtomasyonu): `kerem.basar@dernekotomasyonu.org.tr` · diğer dernekler: `baskan@assoc-0X.org.tr`
- Üye: `ahmet.karahan@dernekotomasyonu.org.tr` (UYE-1001)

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
  Dernek.Persistence.SqlServer/   SqlServer provider + kendi migration seti + design-time factory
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

## Veritabanı: PostgreSQL (varsayılan) ↔ SQL Server geçişi

Model provider-bağımsızdır: enumların İngilizce adları string olarak saklanır, `decimal(18,2)`,
jsonb/array gibi provider-özel tip yoktur. Her provider'ın **kendi migration assembly'si** vardır.

Varsayılan PostgreSQL (`src/Dernek.Web/appsettings.json`):

```json
"Database": { "Provider": "PostgreSql", "AutoMigrate": true, "Seed": true },
"ConnectionStrings": {
  "PostgreSql": "Host=localhost;Port=5432;Database=dernek;Username=postgres",
  "SqlServer":  "Server=localhost,1433;Database=dernek;User Id=sa;Password=...;TrustServerCertificate=True"
}
```

SQL Server'a geçiş:

1. `Database:Provider` değerini `SqlServer` yapın ve `ConnectionStrings:SqlServer`'ı düzenleyin.
2. Uygulamayı başlatın (AutoMigrate bu provider'ın migration'larını uygular) veya:
   `dotnet ef database update --project src/Dernek.Persistence.SqlServer --startup-project src/Dernek.Persistence.SqlServer --context DernekDbContext`
3. Yeni migration eklerken ilgili provider projesinde üretin:
   `dotnet ef migrations add <Ad> --project src/Dernek.Persistence.PostgreSql --startup-project src/Dernek.Persistence.PostgreSql --context DernekDbContext`
   (SqlServer için proje adını değiştirin.)

İki provider için de `InitialCreate` ve `EnglishEnumValues` migration’ları vardır. `EnglishEnumValues`, eski Türkçe enum metinlerini İngilizce karşılıklarına dönüştürür; Türkçe arayüz etiketleri `DisplayNames` içinde korunur.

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

- Parolalar PBKDF2-SHA256 ile hashlenir. Demo parolası `DernekOtomasyonu2026!` — production'da değiştirin.
- Login POST uçları (`/auth/admin-login`, `/auth/association-login`, `/auth/member-login`) antiforgery'sizdir
  (Blazor interactive formları için pratik yol); production'da antiforgery/token eklenmesi önerilir.
- Yazı boyutu ayarı (16/18/20px) ve koyu tema `localStorage`'da saklanır (`dernek.js`).
