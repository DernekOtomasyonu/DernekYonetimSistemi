# Dernek ERP — Geliştirme Planı ve Kabul Kriterleri

**Güncel durum (29 Aralık 2026)** · Faz 0–6 için önceki geliştirme kabulü kayıtlıdır. Faz 7–17 kapsamındaki teslimler aşağıda izlenir. [Kurban tahsilatı ve saha bağlantısında](#kurban-tahsilatı-ve-saha-bağlantısı) üç mali kontrol hatası giderildi. Faz 18 pilot kabulü açıktır.

Bu doküman [ANALYSIS](ANALYSIS.md), [ARCHITECTURE](ARCHITECTURE.md), [DATABASE](DATABASE.md), [API](API.md) onayından sonra uygulamaya geçilecek sıralamayı tanımlar. Tasarım sonrası uygulama teslimleri tarih sırasıyla kaydedilmiştir. Hem 17 iş sırası hem de 27 fonksiyonel modül izlenir.

## 1. Geliştirmeye geçmeden karar alınacak konular (Phase 0)

- Mevcut dernek ve modül yetkilerini doğrula, pilot derneği belirle.
- Operasyonel kapsam (kurban türleri/kapasiteler, izin, vekâlet geçerliliği, yerel saha uygunluk kanıtları) dernek yetkilisi ve uzmanlar tarafından onaylanmalı. Yazılım fiziki işlem prosedürü tayin etmez.
- Mevcut ERP'nin migration baseline, provider'ları, test durumu, veri kalitesi; canlı veri kopyalanmadan önce maskeleme. Legacy QurbaniRecord ve Donation eşleşmesi güven seviyeleri. No destructive migration.
- Tenant fail-closed, role/object scope, CSRF, secret store, app service boundaries için mimari karar kaydı (ADR). Donor access ve field identity tek login/principal adapter modeli.
- Finans reversal/refund, currency, partial payment policy (ilk sürüm order all-paid), kampanya kapasite ve rezervasyon TTL, refund after start exception. ERP fiş ve mutabakat otoritesini seç.
- Media storage (pilot existing DB / scalable private store), upload limits, retention, signed/private delivery, transcode worker, privacy review ve device offline test.
- Canlı domain, TLS/Webhook routing, broker/worker job deployment, Telegram bot sahibi, veri saklama, yedekleme ve operasyon destek sorumluları.
- İlk kabul: 5.000 hisse senaryosu, multi-tenant, tek PostgreSQL sağlayıcısı, offline sync ve shared media tasarımı onaylanmadan kod yok.

## 2. İş sıralaması

Kullanıcının ilettiği sıralama esas alınmıştır. Her satır kendi alt modüllerinin gerçek iş akışını, migration, API, UI ve testlerini içermeli. Önkoşul sağlanmadan sonraki iş yapılmaz. Bir özelliğin UI'si daha önce hazırlanırsa feature flag arkasında tutulur; tamamlanmamış dış sağlayıcı/medya işlemi aktifmiş gibi gösterilmez. Aşağıdaki sıra, 27 modülün hepsini kapsar.

| Sıra | Faz / modüller | Öncelik | Bağımlılık ve teslimat kapısı |
|---:|---|---|---|
| 0 | Ortak temel (M12, M27 başlangıç) | Kritik | Tenant/scope, actor, common DTO/error/idempotency, provider/FK baseline, audit/outbox temeli. Country/region/site, versioned rules; unit + isolation + provider migration |
| 1 | Kampanya Yönetimi (M01, M05 sezon başlangıcı) | Kritik | Campaign uzantısı, ülke/bölge bağlantısı, ürün tanımı, sezon ve izin/close gate, gerçek CRUD/approval UI; C/Q API |
| 2 | Bağışçı Yönetimi (M02) | Kritik | Donor/Member service reuse, verified selection, contact/consent, access invite foundation, CRM links; D API, same-name/tenant test |
| 3 | Bağış ve Tahsilat (M03) | Kritik | Sipariş/line/payment allocation temel sözleşmesi, existing ERP Donation/Cashflow/ledger, partial/full, receipt and reversal contract. Fiyat snapshot interface, onaylı fiyat olmadan gerçek sipariş aktivasyonu yok; O API |
| 4 | Vekâlet (M04) | Kritik | EvidenceDocument, per-share coverage, verified/revoked, initial Share identity schema prepared; V API; ödeme ve vekâlet eligibility test |
| 5 | Hisse Yönetimi (M07) | Kritik | Individual unit records, lifecycle/reservation ledger, cardinality, TTL, transactional race, legacy bridge. Phase 6 onaylı fiyat olmadan gerçek satışı aktif etme |
| 6 | Hisse Fiyatlandırma Motoru (M08, M06 kural katmanı) | Kritik | Price versions, overlap, currency/rounding, rule approval, immutable snapshot; önceki sipariş/hisse senaryosu canlı aktivasyon kapısı; PR/SP API |
| 7 | Hayvan ve Grup (M09, M11, M06 uygulama, M05 operasyon sınırı) | Kritik | Approved suitability evidence, slot/capacity, group membership, active unique, history. A/G API + CQ/season; no duplicate group |
| 8 | Otomatik Eşleştirme (M10, M05 plan motoru) | Kritik | 5.000 eligible pay taslak/issue, review/commit transaction, stale/version, rollback/replan. PL API, concurrency/perf |
| 9 | QR/Barkod (M16) | Yüksek | Opaque label, scoped resolution, revoke/print, barcode QR common ID. QR API, no PII/auth via code |
| 10 | Saha Personeli (M13, M14, M12 completion) | Yüksek | HrStaff/Team reuse, field identity, scope/invite, active member, lead assignment. F/FT/L API; access/revoke |
| 11 | Görev Yönetimi (M15, M17) | Yüksek | Plan task allocation, task current owner, state/accept/start/completion event/review. Fiili işlemin yazılı kaydını yönet, expert compliance evidence; T/OP API, field isolation |
| 12 | Telegram Bot (M19, M25 foundation) | Yüksek | Existing TelegramSettings/token/initData, verified staff binding, webhook, inbox/outbox, task notification/retry, failure visibility. TG/N API; native attachment metadata inbox, no unsupported media publish |
| 13 | Telegram Mini App (M20) | Yüksek | Assigned dashboard, task/QR/query, offline command queue/sync, device capture permitted GPS, task state records. TG/T/QR/OP/SY API; medya özelliği Phase 14 tamamlanana kadar feature guarded |
| 14 | Video ve Fotoğraf (M18, M19 attachment, M25 media notifications) | Yüksek | Upload/resume/storage, process worker, dedupe, task/context link, review/publish per-share, CRM bridge, real media; M API; end-to-end offline media acceptance |
| 15 | Bağışçı Portalı (M21) | Yüksek | MemberPortal reuse, verified external donor scope, own order/share timeline/proof, localized presentation, notices/notifications. DP API, peer data not visible |
| 16 | Su Kuyusu (M22, M23, M24) | Yüksek | ProjectEvent extension, fixed/flexible product, multiple donors, payment allocations, milestone dependencies/delivery, tasks/media/Telegram integrated. W API + existing O/M/T; actual confirmed net funding |
| 17 | Raporlama (M26, M27 completion, M25 final) | Orta | Trusted metrics, export, audit details, retry/reminder dashboard, projections/reconciliation and retention. R/AU/N API; all module acceptance cross-check |
| 18 | UAT / pilot / production | Kritik | Real tenant migration, role isolation, HTTPS/test bot, live ops (authorized safe field work), 5k/scale, backup restore, pilot release, incident playbook, security/privacy review |

Not: M27 audit ve M25 idempotent event altyapısı sona bırakılmayacak; ilk finans işleminden itibaren audit/outbox zorunludur. Son faz kullanıcı ekranı/rapor/notification operasyonlarını tamamlar. M12 ülke/bölge master faz 0 ve saha scope faz 10'da; M06 kapasite kuralı faz 6'dan hayvan faz 7'ye, M17 state kayıtları faz 11'de, M18 kanıt yüklendikten sonraki onay/teslim faz 14'te tamamlanır. Böylece 27 modülün hiçbiri unutulmaz.

### 27 modül izlenebilirlik tablosu

| Modül | Faz | Zorunlu test ID |
|---|---:|---|
| M01 Kampanya | 1 | M01-T |
| M02 Bağışçı | 2 | M02-T |
| M03 Bağış/Tahsilat | 3 | M03-T |
| M04 Vekâlet | 4 | M04-T |
| M05 Kurban Organizasyonu | 1,7,8 | M05-T |
| M06 Büyükbaş/Küçükbaş | 6,7 | M06-T |
| M07 Hisse | 5,6 | M07-T |
| M08 Fiyat | 6 | M08-T |
| M09 Hayvan | 7 | M09-T |
| M10 Eşleştirme | 8 | M10-T |
| M11 Grup | 7 | M11-T |
| M12 Ülke/Bölge | 0,10 | M12-T |
| M13 Saha Personeli | 10 | M13-T |
| M14 Saha Ekibi | 10 | M14-T |
| M15 Görev Atama | 11 | M15-T |
| M16 QR/Barkod | 9 | M16-T |
| M17 Kesim Operasyon Kayıtları | 11,14 | M17-T |
| M18 Medya | 14 | M18-T |
| M19 Telegram Bot | 12,14 | M19-T |
| M20 Telegram Mini App | 13,14 | M20-T |
| M21 Bağışçı Takip | 15 | M21-T |
| M22 Su Kuyusu | 16 | M22-T |
| M23 Su Kuyusu Hisse | 16 | M23-T |
| M24 Aşama/Teslim | 16 | M24-T |
| M25 Bildirim | 12,14,17 | M25-T |
| M26 Rapor | 17 | M26-T |
| M27 Audit | 0–17 | M27-T |

## 3. Her faz için Definition of Done

1. Mevcut modül ve ilgili Business/UI/DbContext migration analizi; reusable bileşenler seçili, kapsam küçük.
2. Domain invariants, FK/unique/index ve transaction; yeni model için PostgreSQL migration, migration diff reviewed.
3. Gerçek uygulama servisi/DTO, merkezi API sözleşmesi, permission/object scope, idempotency, audit ve hataların kullanıcıya güvenli bildirimi.
4. Ortak Blazor UiGrid, RecordFormDialog, UiSwitch, UiRichTextEditor, UiAlert; form ve tüm butonlar gerçek servis/API; light/dark ve mobil. EN/TR etiketleri; enumlar English.
5. Mevcut çalışan ekranlar/regression. Kullanıcıya boş demo veya sahte başarı göstermeme; future dependency ise açık feature flag.
6. Unit/domain tests, SQLite servis testleri, gerçek PostgreSQL migration/integration/concurrency, HTTP auth/contract, UI event, gerekiyorsa gerçek Telegram sandbox ve device UAT.
7. Testler çalıştırılır ve hatalar düzeltilir; API.md/DATABASE.md ve ilgili plan status güncellenir, yeni riskler listelenir.
8. Tamamlanan fazın dosya listesi, migration'lar, test sayısı/sonucu, kalan istisnalar ve rollback/release note kullanıcıya raporlanır. Onay olmadan production deployment, finans silme veya public data export yapılmaz. Bir faz tamamlanmadan sonraki faza otomatik geçilmez.

Geliştirme komutu şablonu:

> Geliştirme planındaki sıradaki onaylanmış fazı geliştir. Önce mevcut mimariyi ve bağımlılıklarını incele. Mevcut standartlara, tenant izolasyonuna, audit, transaction ve idempotency kurallarına uy. Gerekli migration, backend/API, frontend, erişim, hata yönetimi ve gerçek veritabanı entegrasyonunu tamamla. Unit ve integration testlerini yazıp çalıştır; hataları düzelt. Dokümantasyonu güncelle. Dosya ve veri değişikliği, test sonucu ve açık iş raporla. Sonraki fazı başlatma.

## 4. Minimum modül test kataloğu

ARCHITECTURE'nin her bölümündeki hata/test maddeleri geliştirme kriteridir. Aşağıdaki testler otomatikleştirilmeli; yeni test dosyalarının isimleri uygulama aşamasında belirlenir.

| Test ID | Pozitif senaryo | Negatif / sınır / yarış |
|---|---|---|
| M01-T | Geçerli kampanya yayın, gerçek ürün/policy | Kapanmış/izinsiz, yanlış tenant, kapanışta açık işler |
| M02-T | Var olan donor ID, member-linked ve nonmember | Aynı ad farklı kişi, duplicate identity, tenant/owner, revoked access |
| M03-T | 2 kısmi confirmed ödeme net total'i tamamlar, ledger doğru | Mükerrer ref, onay yarış, currency mismatch, pending, kapalı dönem, reversal |
| M04-T | Bir vekâlet birden çok aynı order payı kapsar | Missing/evidence mismatch, revoke before commit, expiry, cross order |
| M05-T | 5.000 eligible pay plan preview ve commit | Eksik pay/kanıt issue, stale plan, plan approval yok, closure block |
| M06-T | Onaylı tür kapasite versiyonu snapshot | Negatif capacity, overlap, approved rule değiştirme |
| M07-T | Donor N pay, unique unit, doğru rezervasyon | Last capacity race, expiry vs confirm, refund lock |
| M08-T | Etkin fiyat deterministic ve geçmiş snapshot | Overlap, invalid date/currency, zero/negative, rounding |
| M09-T | Approved animal slot sayısı doğru | Duplicate tag, wrong product/site, active capacity change |
| M10-T | Same input determinism, preview no side effect | Parallel allocation/commit, double share/slot, stale/revoked |
| M11-T | Bir grup birden fazla hayvan; group shares derived | Aynı hayvan iki aktif grup, scope mismatch, started removal |
| M12-T | Tenant bölge hiyerarşisi ve site/timezone | Cross country parent, cycle, cross tenant |
| M13-T | Verified active staff identity | Duplicate link, privilege escalation, inactive/revoked session |
| M14-T | ERP mevcut ekip + season/region scope | Yanlış lead/region, duplicate membership; task active release issue |
| M15-T | Assignment kabul, report ve bağımsız onay | Yetkisiz kişi, reassignment conflict, duplicate ack, expiry |
| M16-T | Scoped QR resolve ve print/revoke | QR copy is not authentication, expired/revoked/cross tenant |
| M17-T | İzinli personelin olay kaydı ve reviewer; evidence | Missing assignment/payment/proxy/approval, duplicate event, reviewer separation |
| M18-T | Gerçek video upload/worker/1 asset N shares publication | Invalid/corrupt/MIME, duplicate; interrupted chunk, unauthorized media, privacy rejection |
| M19-T | Synthetic signed provider test + sandbox bot real send receipt | Wrong bot/update duplicate/revoke/429/timeout; fail does not mark delivered |
| M20-T | Telefonla task fetch, offline queue, re-connect ack | Expired initData, invalid token, offline stale conflict, lost GPS permission; multi-device duplicate |
| M21-T | Donor yalnız kendi share/contribution proof'ları | Aynı isim/başka ID, access revoked, unpublished, peer data |
| M22-T | ERP ProjectEvent 1:1 extension, region plan/approved | Duplicate project extension, invalid region/close blocked |
| M23-T | 2 donor aynı project, 1 donor N shares + flexible | Kısmi/fazla fon, refund/replay, farklı para ve scope |
| M24-T | Stage dependencies, reviewer + proof delivery | Cycle, missing prerequisite, duplicate delivery, stale offline |
| M25-T | Event→deduped notification→actual adapter receipt | Consent withdrawn, retries/backoff, provider unknown, invalid recipient |
| M26-T | Confirmed/allocated/completed distinct metrics, proper period | Duplicate joins/döviz karışımı, CSV injection, scope/export expiry |
| M27-T | Transaction critical record + audit/outbox, correlation | Cross tenant read, rollback, immutable history, token/PII logging |

## 5. Cross-cutting test paketi

### Veri ve eşzamanlılık

- SQLite unit/integration hızlı test için; production semantiği (Serializable, duplicate NULL, FK, sequence, concurrency) PostgreSQL gerçek instance disposable DB. Migration fresh install + mevcut snapshot upgrade + rollback dry-run. Üretim verisinde test seed çalıştırma.
- İki tenant aynı Code, aynı donor adı, aynı ürün/tür; API response yalnız tenant scope. Composite FK cross tenant insert başarısız. Null tenant query'ler yeni servislerde fail-closed. Authorized platform global read ayrı.
- 100 eşzamanlı rezervasyon / 1 kalan kapasite: en fazla 1 accepted. 2 plan aynı slot → bir commit, diğeri stale/conflict. 2 payment verify → tek ledger/receipt/eligible event. Tx exception with rollback; no half rows. Offline event duplicate → no double status/notification.
- Reversal actual confirmed state ile net funding hesaplanır, historical record korunur. Report totals compare ERP Cashflow/Ledger; Share allocations distinct.
- Legacy bridge dry-run counts: mapped, ambiguous, pending/confirmed, mismatch. Yeni veri eski form tarafından iki kez oluşturulmaz.

### API / UI

- Actor-scoped DTO ve 401/403/404 ayrımı; state transitions tested only via command; cookie CSRF and bearer scopes; rate limits; blob range authorization. Kimlik/secret test fixture only.
- Her endpoint için success/error contract snapshot/OpenAPI validation. Blazor **gerçek service handler** event test; Mini App actual API integration; no mocked operational rows in release. Mock dış provider timeout/retry için kabul edilebilir.
- Mevcut 61-test baseline geçtiği önceki çalışmada raporlanmış; uygulamaya başlamadan yeniden koşulacak. Yeni test sayı ve pass/fail raporu değiştikçe güncellenir.
- Rich editor kaydet/yeniden aç, Türkçe karakter, dil, dark/light, mobil width, hamburger, drawer, dialog, toast ve keyboard accessibility. UiGrid CSV gerçek kaynak filtre/sıralama, no formula injection. Form field bozulmalarında kayıt olmaz.

### Telegram saha / offline / medya

- Bot getMe/menu + real test bot callback, webhook signature/secret and duplicate update. Admin role olmayan verified field session.
- Device test: Android/iOS Telegram webview kamera/galeri/QR, izin iptali, upload limit, network throttling, phone restart, background unsupported behavior. Tahmini offline değil, açık local pending indicator.
- 50 MiB current upload/pilot, chunked large files after storage, checksum fail, process worker killed/restarted, retry and partial cleanup. Same raw video many shares, thumbnail/redacted publication, signed URL expiration. File access cross tenant and peer donor prohibited.
- Record-only operation lifecycle: staff action starts recorded event; approved video/result review independent; gerçek uygunluk ve saha güvenliği uzman yetkisi. No artificial completion or proof. GPS opt-in not required for general task unless explicit lawful policy.
- Notification failure/unknown downstream status, reconciliation, no duplicate blind retry; actual send only sandbox/test recipient before production; anti-spam and consent.

### Performans / operasyonel hedefler (öneri, test ölçümüyle onaylanacak)

| Senaryo | Başlangıç hedefi |
|---|---|
| 5.000 eligible pay plan preview | server job; 60 sn altında P95 pilot, input ve issue raporu |
| 5.000 pay commit | batch transaction, 120 sn altında hedef; conflict/rollback görünür; kullanıcı request timeout olmaz |
| 50.000 pay read list | server pagination, indexed query; P95 < 1,5 sn test ortamında |
| 50 paralel field users | görev listesi P95 < 2 sn; sync ack kısa; upload separate |
| Worker | backlog/lease/retry visibility, restart sonrası no lost events |
| Media | upload progress, bounded memory/disk, quotas; assets per byte not per share |
| Rapor | snapshot freshness belirtilir, doğruluğa hız feda edilmez |

Bu değerler garanti değil ilk acceptance hedefidir. Pilot environment CPU, disk, provider ve network'ü kayıt altına al; gerçek ölçüm sonucuna göre SLA belirle.

## 6. Release ve geri dönüş

- Her faz feature flag, migration additive. Snapshot/backup ve restore rehearsal; staging data masked; gerçek tenant dışına bilgi gönderme yok. Production seed kapalı, demo hesabı geçerli değil.
- Legacy backfill idempotent, migration dry-run, verified links review; eski kayıtlar korunur. Kabul edilince eski kurban yazma yolu yeni kampanya sipariş servisi'a yönlendirilir, çift finans yazımı kapatılır.
- Webhost, private storage, worker, API, TLS reverse proxy; deploy sırasında migrations önceden uygulanır, fail-closed startup health. Telegram webhook/menu gerçek HTTPS ve owner config; provider secrets environment/secret store, repo dışında; key ring backup.
- Rollback: feature disable ve app previous version compatibility; applied migration veri silmeye zorlanmaz. Finans düzeltme ters kayıt, operasyon düzeltme event, medya withdrawal. No destructive rollback on live data.
- Monitoring (structured log, metrics, health checks, outbox retry, duplicate conflicts, file worker, storage quota, tenant load), alerts ve incident runbook. PI data breach handling, access revocation/retention evidence.
- UAT: iki dernek pilot, finans/kurban/field/medya/Water end-to-end, audit reviewer; gerçek saha koşulları ve ilgili uzmanlar tarafından uygunluk onayı. Bot token erişimi ve alan adı ayrı yetkilendirmeye tabi.

## 7. Raporlama şablonu

Her modül tesliminde: (1) kapsam ve tamamlanan use cases (2) değişen/eklenen dosyalar (3) DB migration her provider ve data impact (4) API endpoints ve auth (5) UI işlevleri (6) test sayı/sonuç, environment ve fail varsa blocker (7) integration evidence (8) remaining external setup/known risks (9) rollback/release gate. Tamamlanmadıysa yüzeysel “100%” yok. Plan bitişinde ayrı kapsam raporu, 27/27 test matrisi ve production readiness onayı.

**Sonraki adım:** Bu 5 dokümanın tasarım kararlarını onaylamak. Onaydan sonra yalnız Phase 0, ardından sıra 1; toplu kod üretimine geçilmez.

## Uygulama ilerlemesi — Kampanya yönetimi

Kullanıcı yönlendirmesi: yardım işlevleri mevcut otomasyon modüllerinin parçasıdır. İlk uygulama mevcut Kampanyalar ekranına entegre edilmiştir. Kampanya taslağı, düzenleme, belgeye dayalı bağımsız onay, kapanış, tenant/yetki kontrolü, audit, PostgreSQL migration ve servis testleri eklendi. Sezon ve ürün tanımı, kapsam/lisans kararı ve HTTP/UI kabul testleri henüz tamamlanmadığından Faz 1 kapanış kapısı açık; Faz 2 başlatılmadı.

Doğrulama: solution build 0 hata; 64/64 test başarılı (3 yeni test). PostgreSQL migration zinciri izole geçici test veritabanında başarıyla uygulandı; tablo ve composite FK doğrulandı. Canlı veritabanına migration uygulanmadı.

### Kaynak araştırması ve yeni alan ayrımları
[OPERATION-RESEARCH.md](OPERATION-RESEARCH.md) kurumların kamuya açık uygulamalarını ve mevcut ERP karşılıklarını içerir. Ödeyen bağışçı, adına kayıt yapılan kişi ve yardım yararlanıcısı ayrı tutulacak. Su kuyusu tam finansman, sabit sponsorluk payı ve esnek fonlama havuzu ayrı modellerdir. Telegram medya kayıtları için doğrulanmış görev bağlamı ve özel yayın erişimi gereklidir. Fiyatlar tarihli ve dernek bazlıdır; kaynaklardaki örnek tutarlar varsayılan 2027 fiyatı değildir.

### Kampanya kataloğu geliştirme
Mevcut Kampanyalar ekranı dönem, ürün, fiyat sürümü gridleri ve kayıt/düzenleme/onay işlemleriyle genişletildi. PostgreSQL CampaignCatalog migration üretildi. Fiyat teklifi sadece uygun katalog kayıtlarından hesaplanır; sipariş ve tahsilat entegrasyonu sonraki fazda. Tam tarayıcı işlem kabulü henüz doğrulanmadı.

### 2026-12-11 — Faz 1 kabul iyileştirmesi
- Kampanya oluşturma/düzenleme bağlı dönem revision'ını günceller; dönem kapanışı ve tarih değişikliğiyle paralel yazımlar ortak concurrency token üzerinden kontrol edilir. Ürün değişiklikleri kampanya, fiyat oluşturma ürün revision'ını da günceller.
- Fiyat teklifinde aktif dönem tarih aralığı ayrıca kontrol edilir. Kampanya API'sinde yetkisiz erişim artık login yönlendirmesi veya HTML hata sayfası yerine HTTP 401/403 döndürür.
- Gerçek Blazor event handler ile SQLite üzerinde dönem, kampanya, ürün ve fiyat taslağı oluşturma testi; stale revision ve kayıt tekrarları için iki ek servis testi.
- Solution build: 0 hata, 41 uyarı; 72/72 test başarılı. Yerel PostgreSQL ile web uygulaması başlatıldı; migration zinciri güncel, ana sayfa 200, anonim katalog GET ve dönem POST 401. Yeni migration gerekmiyor. Production değişikliği yok.
- Değişiklikler: CampaignOperationService.cs, CampaignCatalogService.cs, Program.cs, CampaignOperationTests.cs, MemberRegistrationUiTests.cs. Veri geri alma gerekmiyor; uygulama sürümü geri alınabilir.
- Açık kabul maddeleri: tam HTTP yetki/antiforgery matrisi, gerçek tarayıcı mobil/EN kabul, pilot dernek seçimi ve gerçek provider eşzamanlılık testi. Mevcut bağımlılıklarda NU1903 güvenlik uyarıları da takip edilmeli. Faz 1 tamamlandı işaretlenmedi; Faz 2–18 başlatılmadı.

### 2026-12-11 — Tek veritabanı ve gerçek provider kabulü

- Kullanıcı kararı: Çalışan uygulama yalnız bir PostgreSQL veritabanına bağlanır; iki canlı veritabanı, senkronizasyon veya ikinci mali sicil yoktur.
- Provider seçimi geçersizse başlangıçta hata verilir; sessizce PostgreSQL'e geçilmez.
- `CampaignProviderTests.cs` PostgreSQL için migration ve eşzamanlılık kabul senaryosunu çalıştırır. İki bağımsız DbContext, **aynı** test veritabanındaki dönem kaydını kullanır. Eski revision ile ikinci yazım reddedilir; kampanya ve audit dahil bütün başarısız işlem geri alınır.
- Testler yalnız yeni, boş ve adı `dernek_codex_test_` ile başlayan geçici DB ile açılır. Ayar: `DERNEK_TEST_POSTGRESQL`. Ayar yoksa PostgreSQL kabul testi atlanır. Test DB production bağlantısı değildir.
- Gerçek PostgreSQL sonucu: 73 başarılı, 0 başarısız, 1 eski alternatif sağlayıcı testi atlanmıştı (artık kapsam dışı). Faz 1 kabul kapısı halen açık. Yeni migration yok; canlı veri değişmedi.

- İzole yerel PostgreSQL üzerinde gerçek HTTP/cookie oturumlarıyla doğrulandı: anonim GET/POST 401, üye GET 403, yönetici GET 200, antiforgery olmayan POST 400, token ile dönem oluşturma 200, oluşturan yöneticinin kendi onayı 409 ve başka tenant listesinde yeni dönemin bulunmaması. Tarihler API sözleşmesine uygun UTC Z biçiminde gönderildi.
- Solution build: 0 hata, 43 uyarı. Kalan kabul: gerçek tarayıcı mobil/EN ve yetkili pilot kapsamı.

### 2026-12-11 — Faz 0/1 konum sicili ve komut bütünlüğü

- Mevcut Kampanya Yönetimi ekranına ülke/bölge sicili ve üst bölge/IANA saat dilimi kaydı eklendi. Kampanya create/update bölge siciline bağlanabilir. Legacy konum metni korunur; saha site/branch ve scope yönetimi daha sonraki planlanan konum/saha işine dahildir.
- Kampanya oluşturma replay kontrolü değişmez hash ile doğrulanıyor. Farklı içerikli komut tekrarı, eşleşmeyen legacy kampanya bağlantısı reddediliyor. Başarısız DB yazımı sonrası takip edilen kirli kayıtlar temizleniyor.
- İzin değerlendirmesi yalnız taslak operasyon kampanyasında Compliance yetkisiyle yapılır, revision değişir ve eski onay isteği reddedilir. UI izin kaydı sonrasında güncel revision ile yenilenir. Onay sonrası doğrudan izin değişikliği engellenir.
- PostgreSQL için CampaignCreationIntegrity ve OperationRegionCatalog additive migration. Gerçek PostgreSQL fresh install, eşzamanlılık rollback ve cross-tenant FK testi; Blazor gerçek event handler ile bölge kaydı ve kampanya ilişkilendirme. 76 başarılı, 0 başarısız, 1 eski alternatif sağlayıcı testi atlanmıştı (artık kapsam dışı). HTTP 401/403/400/409/200, bölge oluşturma/replay/tenant filtreleme ve kampanya bölge ilişkilendirme başarılı.
- `.github/workflows/provider-tests.yml` ile PostgreSQL disposable DB otomatik kabul akışı hazırlanmıştır; henüz remote CI çalıştırılmadı.
- Yerel tarayıcı erişim servisi açılmadığından gerçek mobil/EN browser kabulü çalıştırılamadı. Pilot ve tarayıcı kabulü açık. Sonraki faz başlatılmış gibi gösterilmez. Canlı veri, production deploy veya dış gönderim yok.
- Rollback: uygulama sürümü geri alınabilir; eklenen nullable kolon ve bölge kayıtları canlı ortamda silinmez; migration geri alma yalnız disposable test DB için.

### Faz 1 kabul kontrolleri — ek doğrulama

- Provider testine disposable veritabanı rollback/upgrade eklendi. CampaignCatalog seviyesine geri dönülüp sonraki iki migration yeniden uygulandı; mevcut kampanya, kimlik ve sezon bağı korunuyor, geçmiş komut özeti/konum uydurulmuyor. PostgreSQL gerçek engine sonucu: 76 geçti, 0 başarısız, 1 eski alternatif sağlayıcı testi atlanmıştı (artık kapsam dışı).
- Gerçek HTTP kabulü: ikinci sentetik yönetici ile dönem onayı, ürün ve fiyat oluşturma, bağımsız fiyat onayı, taslakta fiyat teklifi reddi, sentetik belge fixture ile kampanya onayı, iki birim için doğru fiyat teklifi ve kapanış sonrası teklif reddi başarıyla doğrulandı. Başka tenant yazma talebi 404. İzin kaydetme ayrı servis/UI testiyle doğrulanmıştır. Bu kanıt gerçek resmî izin değildir.
- Tarayıcı erişim servisi tekrar denenip erişilemedi. CI akışı hazır ancak uzak branch/PR çalıştırılmadı. Pilot ve tarayıcı kabulü olmadan Faz 1 kapatılmadı.
- Test uygulaması kapatıldı ve yalnız bu kontrol için oluşturulmuş disposable DB'ler kaldırıldı. Canlı veriye dokunulmadı.

### Kullanıcı kararı — yalnız PostgreSQL

- Alternatif SQL Server sağlayıcısı kaldırılmıştır. Bu sağlayıcının çalışma testi artık bir kabul koşulu değildir. PostgreSQL gerçek engine, migration, rollback, concurrency ve tenant izolasyonu şartları devam eder.
- Uygulamada tek sağlayıcı, tek bağlantı ayarı, tek migration assembly; PostgreSQL CI kabul akışı ve testler korunur.
- PostgreSQL-only doğrulama: solution build 0 hata (28 uyarı), 76/76 test başarılı, atlanan test yok. Gerçek disposable PostgreSQL üzerinde fresh migration, rollback/upgrade, concurrency ve composite FK testleri geçti. Webhost yalnız PostgreSQL ile başladı, 23 migration uygulandı, ana sayfa 200, anonim korumalı API 401. Eski alternatif sağlayıcı ayarı başlangıçta reddedilir. Canlı DB değişmedi.
- Çalışan uygulamanın bağımlılıklarında emekliye ayrılan sağlayıcı veya SQL Client paketi bulunmuyor; SQLite yalnız hızlı otomatik test fixture'larında kullanılır. SQL Server kabul kapısı kapsam dışıdır.

### Faz 0/1 — geliştirme kabulü tamamlandı

- Konum siciline saha, isteğe bağlı ERP şubesi, bölgeden devralınan saat dilimi, aktiflik ve concurrency eklendi. Kampanya/saha değişiklikleri için PII içermeyen kalıcı outbox temeli kuruldu; dış teslimat worker'ı kendi fazında.
- PostgreSQL `OperationSitesAndOutbox` migration additive; fresh/rollback/upgrade ve transaction rollback başarılı. UI mevcut UiGrid/RecordFormDialog bileşenlerini kullanır.
- Kampanya ekranında TR/EN dil seçimi, grid ve dialog etiketleri, tarihler ve tutarlar yerelleştirildi. Gerçek Chrome, 390×844 mobil boyutta oturum açma, kampanya rotası, EN seçimi, bölge oluşturma ve sayfada yatay taşma kontrolü başarılı. Test ilk yüklenme hatası buldu; düzeltme sonrası geçti. HTTP saha oluşturma/idempotency/tenant izolasyonu/aktiflik/stale revision başarılı.
- Tam paket: 78/78 test başarılı, 0 atlanan. PostgreSQL dışında runtime DB yok. `CampaignBrowserTests` yalnız `DERNEK_TEST_BROWSER_URL` loopback test host'u ve development demo seed ile çalışır; kullanıcı makinesindeki canlı oturum kullanılmaz.
- Faz 0 ortak temel ve Faz 1 kampanya **geliştirme kabulü** tamamlandı. Mevcut ERP dernek aktifliği ve yetkileri kullanılmaktadır; ayrı lisans/ürün açılmaz. Gerçek müşteri/pilot ve production rollout onayı Faz 18 kapsamına bırakılır; canlı kullanım başlatılmadı. Saha ekibi scope ve worker, planlanan ileri fazlarda tamamlanacak. Sıradaki geliştirme Faz 2 (Bağışçı Yönetimi).

### Faz 2 — Bağışçı Yönetimi geliştirme kabulü tamamlandı

- Mevcut MemberService/Donors ve bağışçı ekranı tekrar kullanıldı; ayrı sicil/ürün yok. Actor/aktif tenant fail-closed, Membership/Finance/Privacy sınırları, minimal sayfalı arama ve yetkili detay, profil revision ve idempotent command. Aynı isimli farklı kimlikli kişiler ayrılır; mükerrer aynı kimlik/üye DB unique kısıtı ile reddedilir. Eski veri belirsizliğinde migration sayısal review isteyip durur.
- Kanıta dayalı CRM ilişkilendirme/iptal ve erişim talebi hazırlama/iptal, contact revision uyarısı. Gönderilmiş veya aktif erişim gösterilmez; gerçek davet teslimi ve donor session Faz 15 işi. Mevcut bağışçı listesinde Erişim ve CRM diyaloğu, TR/EN dil seçimi ve gerçek kayıt/arama işlemleri.
- Dosyalar: MemberService.cs, DonorRelationshipService.cs, DonorAccess.cs, Membership.cs, Configurations.cs, DernekDbContext.cs, ServiceCollectionExtensions.cs, DonorEndpoints.cs, ortak tenant API filtresi, Program.cs, MembersSection.razor, DonorRegistrationDialog.razor, DonorRelationshipDialog.razor, testler ve iki additive PostgreSQL migration.
- 80/80 test başarılı, 0 başarısız/atlanan; gerçek PostgreSQL fresh/rollback/upgrade, duplicate unique ve composite member FK testi, same-name, tenant, replay, stale profile, revoke, gerçek Blazor event handler ve Chrome 390×844 EN donor formu/arama/CRM erişim ekranı geçti. HTTP anonim 401, üye 403, CSRF 400, tenant dışı 404, stale/revoke replay 409; create/update, erişim hazırlığı/iptal, CRM link/iptal 200/204.
- CI PostgreSQL + headless Chromium fixture ile genişletildi; remote CI henüz publish edilmedi. Canlı tenant ve production pilot Faz 18; aktif gönderim yapılmadı. Mevcut paket güvenlik uyarıları release review'da ele alınacak. Rollback uygulama sürümü geri alınabilir; yeni ilişki kayıtları canlıda silinmez.
- Faz 0–2 geliştirme kabulü tamamlandı. Sıradaki Faz 3: sipariş / bağış ve tahsilat entegrasyonu. M02 dış davetin gerçek teslimi Faz 15'te, ödeme Faz 3'te ele alınacaktır.

### Faz 3 — Bağış ve tahsilat geliştirme kabulü tamamlandı

- Mevcut Bağış Yönetimi ekranına kampanya siparişleri, çoklu ürün satırı, yayınlı fiyat snapshot, ödeme kaydetme, detay, iptal, iade talebi/iptal; bağımsız belgeli ödeme ve iade onayı mevcut Finans/Nakit Akışı üzerinden. TR/EN ve 390×844 gerçek Chrome kabulü.
- Tek ERP mali sicili: Donation/Cashflow/Ledger, partial/full ve pending ayrımı, net refund, bağımsız onay, tutar/para birimi/kanal/replay/unique reference; kapalı muhasebe ve banka dönemi kontrolü. İade orijinal kaydı değiştirmez; kur farkı varsa onaylı muhasebe eşlemesi ile dengelenir. Kurban/su kuyusu satışları ileri faz ürün/kapasite/proje kurallarına kadar kapalıdır.
- Dosyalar: CampaignOrder.cs, CampaignOrderService.cs, FinanceService.cs, CampaignOperationService.cs, OperationEventKind, enum/DisplayNames, Accounting.cs, DernekDbContext.cs, CampaignOrderEndpoints.cs, Program.cs, DI, CampaignOrdersSection.razor, DonationsSection.razor, accounting UI, CampaignOrderTests.cs, OrderBrowserTests.cs, provider test ve üç PostgreSQL additive migration.
- Gerçek PostgreSQL fresh/rollback/upgrade, iki context stale payment rollback, kısmi ödeme ve duplicate ref, pending cancel, TRY ve USD ters kayıt, onaysız kur farkı hesabı reddi, net tutar ve balanced journal; **83/83 başarılı**, atlanan yok. Gerçek HTTP 401/403/400/404/409, create/pending/confirm/replay/refund/reversal 200/204. Browser erken prerender seçim hatası ve shared context eşzamanlı yükleme hatası düzeltilip yeniden test edildi.
- Canlı DB veya gerçek para transferi yok. Resmî rapor geçmişi gross ve refund ayrımıyla Faz 17'de genişletilecek; gerçek müşteri pilotu Faz 18. Sıradaki Faz 4: Vekâlet belge ve kapsam kayıtları.

### Faz 4 — Vekâlet geliştirme kabulü tamamlandı

- Mevcut sipariş detayında TR/EN vekâlet belge ekranı; sabit ürün satırlarına taslak birim kimliği, bir belge çok birim, arşiv kanıtı, bağımsız inceleme/onay/red, geçerlilik, çakışan aktif kapsam engeli ve iptal geçmişi. Onaylı belge tahsilat veya gerçek fiziksel işlem uygunluğu değildir; satış sonraki kurallara kadar kapalı.
- ProxyAuthorization.cs, ProxyAuthorizationService.cs, OrderProxySection.razor, CampaignOrderService/Section, CampaignOrderEndpoints, DI, DbContext ve ProxyAuthorizationAndShareIdentities PostgreSQL migration. Outbox/audit ve composite tenant/order FK. Açık belge varken sipariş iptal edilmez.
- 85/85 test başarılı, atlanan yok. Gerçek PostgreSQL fresh/rollback/upgrade, aynı order satırı, cross-order/kanıt, bağımsız review/expired/revoke; HTTP other tenant 404, creator review 409, independent/revoke 204. Chrome 390×844 EN belge formu + kapsam seçimi başarılı. Campaign/donor dil geçişindeki erken prerender yarışı da regresyon testleriyle düzeltildi.
- Canlı veri, harici gönderim veya fiziksel süreç yürütülmedi. Sıradaki Faz 5: hisse sicili ve kapasite rezervasyonu.

### Faz 5 — Hisse ve rezervasyon geliştirme kabulü tamamlandı

- Sipariş birimi sicili durum/history, kampanya ve isteğe bağlı ürün kapasitesi, TTL, idempotent reserve, release ve expiry, sipariş iptalinde rezervasyonun bırakılması ve birim geçmişi. Ürün kapasitesi ayrılan miktarın altına düşürülemez. Legacy review salt okunur ve belirsiz eşleştirme yapılmaz.
- ShareReservation.cs, ShareLifecycle.cs, ShareReservationService.cs, ProxyAuthorizationService, CampaignCatalogService, CampaignOrderService, DbContext, CampaignOrderEndpoints, DI, OrderProxySection/CampaignOperationsSection/QurbaniSection UI, ShareReservationsAndHistory migration, gerçek provider ve browser testleri.
- 86/86 test başarılı, 0 atlanan. Gerçek PostgreSQL fresh/rollback/upgrade, son kapasite için iki concurrent oturum → sadece bir commit, TTL/early expiry, release, stale revision, unique/FK, history. Chrome 390×844 EN rezervasyon ve belge formu, HTTP 404/409/204/200, replay, history ve legacy summary başarılı.
- Eski metadata birim kimlikleri Draft olarak korunur; uydurma finans veya geçmiş olay yok. Kurban/su kuyusu tahsilatı halen kapalı; sonraki faz bağımsız belgeli kural ve fiyat aktivasyonu. Canlı veri/gerçek fiziksel işlem yok.

### Faz 6 — Fiyat ve belgeli kural sürümleri geliştirme kabulü tamamlandı

- Kampanya kataloğunda arşiv kanıtlı kural taslağı, bağımsız inceleme, sürüm ve emeklilik; ürün/fiyat bağlantısı ve değişmez sipariş snapshot. Fiyat yayınlama/emeklilik kanıtı ve aktif rezervasyon kontrolü; finansal tahsilat/vekalet kapsamı ayrı değerlendirilir.
- Gecikmiş gerçek tahsilat finans sicilinde kalır, kapasite uygunluğu uydurulmaz: FundingIssue ve rezervasyon geçmişi; iade ters kaydıyla net finans durumu güncellenir. Fiziki uygunluk veya uygulama talimatı verilmez.
- CampaignCatalogService, ShareFunding, FinanceService, CampaignOperationsSection, CampaignOrderService, CampaignOperationEndpoints, SpeciesRule, CampaignOrder ve PostgreSQL ApprovedRulesAndShareFunding migration; TR/EN arayüz.
- **88/88 test başarılı, 0 atlanan**: gerçek PostgreSQL fresh/rollback/upgrade, iki kısmi tahsilat, belge revokasyonu, gecikmiş tahsilat, iade, gerçek Chrome mobil kural formu. HTTP bağımsız inceleme 204, self-review ve stale 409, diğer tenant 404.
- Canlı veriye işlem yapılmadı. Geri dönüşte yeni finans kayıtları silinmez; canlı kullanım pilot onayına tabidir. Sıradaki Faz 7.

### Faz 7 — Belge sicili ve bağımsız inceleme (kısmi)

- Kampanya arşiv belgesi ve bağımsız inceleme kaydı; mevcut EvidenceDocument, kampanya ve kullanıcı yetkisi kullanılır. TR/EN kampanya ekranında arama/filtre, kayıt ve inceleme. İncelendi durumu fiziki uygunluk/işlem izni değildir.
- CampaignEvidenceReview, CampaignEvidenceReviewService, CampaignOperationEndpoints, CampaignOperationsSection; yeni additive PostgreSQL CampaignEvidenceReviews migration. Composite tenant FK, referans unique, stale revision, aynı aktörün incelemesi engeli ve audit.
- Gerçek PostgreSQL fresh/rollback/upgrade ve Chrome dahil tüm paket 89/89; ek gerçek Blazor event testi başarılı. HTTP anonim 401, oluşturma/replay 200, kendi kaydını inceleme ve stale 409, diğer tenant 404, bağımsız inceleme 204.
- Faz 7 tam kabulü yapılmadı: fiziksel operasyon gruplaması ve slot/atama motoru uygulanmadı. Sonraki faz kabulü yapılmadı. Canlı veri değişmedi. Yeni arşiv kayıtlarının üretim ortamında korunması nedeniyle rollback yalnız uygulama sürümünde değerlendirilmelidir.

#### Faz 7 ilerlemesi — taslak hayvan sicili

Kampanya ekranına TR/EN hayvan sicili, taslak oluşturma ve listeleme eklendi. CampaignAnimalService ve CampaignAnimalDrafts PostgreSQL migration’ı kampanya/ürün, saha, kural ve belge bağlantılarını dernek kapsamında tutar. Aynı kampanyada normalize edilmiş etiket benzersizdir. SQLite ve gerçek PostgreSQL testinde taslak oluşturma, aynı komutu tekrarlama, içerik uyuşmazlığı ve geçersiz saha denendi. Test veritabanında migration geri alma ve yeniden uygulama geçti. Üretimde taslak veri oluştuktan sonra tabloyu kaldıran Down işlemi veri kaybına yol açar.

Faz kabulü açık. Yetkili uygunluk incelemesi, slotlar, grup üyeliği ve geçmişi ile bölgesel yetki doğrulaması eksik. Canlı geçiş yapılmadı.

Son doğrulamada PostgreSQL, Blazor ve mevcut mobil Chrome senaryolarını içeren 89 testin tamamı geçti. Yeni taslak sicilinin servis akışı test edildi. Yeni sicil formuna özel uçtan uca mobil senaryo açıktır.

## 11 Aralık 2026 uygulama teslimi

| Faz | Mevcut ERP içinde uygulanmış işlev |
|---|---|
| 7 | Kampanya sicilinde belgeli bağımsız uygunluk incelemesi, bölge yetkisi, kapasiteden üretilen slotlar, grup üyeliği ve değişiklik geçmişi |
| 8 | Hisse ve slot eşleştirme taslağı, eksik kayıtlar, manuel düzeltme, ayrı onay, yeniden kontrol ile kesinleştirme ve belgeli geri alma |
| 9 | Aynı kişisel veri içermeyen kodla QR ve barkod basımı, kapsam kontrollü çözümleme ve iptal |
| 10–11 | Mevcut ekip ve personelin sahaya atanması, belgeli Telegram kimlik eşlemesi, görev kabulü, ilerleme, inceleme ve düzeltme |
| 12–13 | Telegram ayarları, imzalı saha erişimi, görev hatırlatması, iki dilde onaylanan şablonlar ve gönderim denemeleri. Mini App görev komutlarını ve seçilen dosyaları cihazda sıraya alır. |
| 14 | Parçalı yükleme, özet doğrulaması, özel medya saklama, yeniden işleme, belgeli gizlilik incelemesi ve farklı yetkilinin yayın onayı |
| 15 | Üye portalında bağışçıya ait sipariş, hisse ve kanıtlar. Dış bağışçı için kısa ömürlü tek kullanımlık erişim kodu, izinli kanal üzerinden davet kuyruğu ve iptal edilebilen oturum |
| 16 | Projeler modülünde su kuyusu katkıları, hedef, bağımlı aşamalar, saha görevleri, net finansman kontrolü ve belgeli teslim |
| 17 | Tarih ve kapsam filtreli tahsilat, iade ve net raporları. Kampanya olayları, saha ve proje kararları ile sicil değişiklikleri için kişisel metin içermeyen denetim geçmişi, yetki kontrollü CSV ve süre sonunda temizleme |

**Doğrulama.** Web projesi Release olarak 0 hata ve 4 uyarıyla derlendi. İzole PostgreSQL veritabanı son migration’a yükseltildi. EF model farkı bildirmedi. Özel biçimli yedek boş bir veritabanına geri yüklendi. Kaynak ve geri yüklenen kopyada 49 migration, 95 tablo ve 4 örnek dernek sayıldı. Yerel oturumla su kuyusu, rapor, denetim ve bildirim şablonu API’leri JSON döndürdü. Denetim CSV’si yetkili oturumla oluşturulup indirildi. Üye yardım sayfası ve Mini App statik dosyaları HTTP 200 verdi. Yeni otomatik testler kullanıcının talebiyle ertelendi.

**Açık işler ve kabul.** Bağışçı daveti için SMTP ve Twilio SMS gönderim desteği eklendi. Pilot derneğe ait sağlayıcı kurulumu ve gerçek teslim doğrulaması açık. Denetim CSV’si yapısal olay kayıtlarını kapsar. Serbest metinli eski ERP kayıtlarında nesne düzeyinde ilişki bulunmayabilir. Gerçek cihazda kesinti ve medya devamı, genel yetki/regresyon paketi ve saha/pilot kabulü açık. İzole ortamda 5.000 hisse ve eşzamanlı plan sonucu aşağıda kayıtlıdır. Kayıtlı pilot bot Telegram üzerinden doğrulandı. Dernek ayarlarında Mini App adresi boş, Telegram tarafında menü adresi ve webhook tanımlı değil. Canlı kurulum için derneğin dışarıya açık HTTPS uygulama adresi gerekiyor.

**Geri dönüş.** Canlı veritabanında migration uygulanmadı. Geçişte önce yedek ve geri yükleme doğrulaması yapılır. Yeni işlem kaydı oluşmuşsa ilgili gönderimler kapatılır, özel dosyalar ve mali geçmiş korunur. Tablo düşüren migration geri dönüşleri kullanılmadan önce veri etkisi ayrıca değerlendirilir.

### Faz 18 · 5.000 hisse kapasite provası

İzole PostgreSQL kopyasında sentetik 100 sipariş, 5.000 uygun hisse ve 1.000 sicil kaydına bağlı 5.000 slot kullanıldı. İki ayrı yönetici yerel HTTP API üzerinden 20 kez taslak oluşturma, bağımsız onay, kesinleştirme, belgeli geri alma talebi ve bağımsız geri alma onayını tamamladı. Her turda son sayfa dahil 5.000 eşleşme ve sıfır istisna kontrol edildi.

| İşlem | 20 turda P95 | En uzun |
|---|---:|---:|
| Taslak oluşturma | 0,814 sn | 1,031 sn |
| Bağımsız onay | 0,432 sn | 0,449 sn |
| Kesinleştirme | 0,515 sn | 0,516 sn |
| Geri alma onayı | 0,088 sn | 0,091 sn |

Aynı hisse ve slotları isteyen iki onaylı plan eşzamanlı kesinleştirildiğinde biri tamamlandı, diğeri HTTP 409 aldı. Veritabanında tek plana bağlı 5.000 ayrı hisse ve 5.000 ayrı slot bulundu. Taslağı oluşturan kişinin kendi planını onaylaması HTTP 409, başka dernek yöneticisinin plana erişimi HTTP 404 döndürdü. Ölçümler yerel Release uygulaması ve izole PostgreSQL içindir. Üretim ağı, harici gönderim ve gerçek saha koşulları ayrı pilot kabulü gerektirir.

Kampanya eşleştirme servisinde kesinleştirme ve geri alma satırları tek işlemde toplu güncellenir. Telegram ayarlarında menü ve webhook adresleri operatörün isteğiyle sağlayıcıdan okunup kayıtlı adresle karşılaştırılır. Mini App, süresi dolan oturumda bekleyen komutları korur. Doğrulanmış kullanıcının saha erişimi sunucu tarafından reddedildiğinde o kullanıcı ve derneğe ait yerel görev kuyruğu ve medya temizlenir.

### Faz 18 · tarayıcıda çevrimdışı görev ve medya provası

İzole PostgreSQL kopyasında, sentetik imzalı saha kimliğiyle 390 × 844 boyutunda Chrome kullanıldı. Görev listesi alındıktan sonra tarayıcı çevrimdışı bırakıldı ve sayfa yenilendi. Görev kabul komutu ile 3.685.204 baytlık MP4 cihazda sıraya alındı. İkinci çevrimdışı yenilemede iki kayıt da korundu. Bağlantı geri gelince video yüklenirken ağ yeniden kesildi. Sunucunun aldığı ilk iki parça korundu, kalan iki parça bağlantı döndüğünde tamamlandı. PostgreSQL’de tek görev kabul olayı ve incelemeye hazır tek video oluştu. İşleme sonrası geçici parça sayısı sıfırdı.

Provada sayfa hata yönlendirmesinin saha erişim reddini HTTP 404’e dönüştürdüğü görüldü. Telegram yollarında özgün HTTP durumu korunacak şekilde düzeltildi. Tekrarda sahadaki üyelik kaldırıldığında API 403 verdi ve tarayıcı ilgili kullanıcının komutunu, medya kuyruğunu ve görev listesini temizledi. İmzasız istek 401 verdi. Uygulamanın statik dosyalarıyla birlikte resmi Telegram JavaScript SDK’sı da çevrimdışı yenileme için önbelleğe alınır. Gerçek Telegram iOS/Android istemcileri, canlı HTTPS bağlantısı ve harici bildirim teslimi pilot kabulünde açıktır.

### Faz 18 · bağışçı erişimi ve kanıt yayını

İzole PostgreSQL kopyasında önceki saha provasından kalan işlenmiş video, incelemeye gönderilmiş örnek görev ve iki ayrı bağışçı kullanıldı. Chrome üzerinden iki bağışçı da bağımsız davet koduyla mevcut üye portalına giriş yaptı. Gizlilik onayını veren yöneticinin aynı medyayı yayımlama isteği HTTP 409 döndürdü. İkinci yönetici yayını onayladıktan sonra kapsam içindeki bağışçı dosyadan 32 baytlık aralığı HTTP 206 ile aldı. Diğer bağışçıya aynı dosya HTTP 404 döndürdü. Yayından kaldırma sonrası portalda beş hisseye bağlı belge bağlantılarının tamamı kalktı ve önceki adres HTTP 404 döndürdü. Manuel çıkış ve yönetici tarafından erişim iptali sonrasında bağışçı API’si HTTP 401 döndürdü. Hatalı kodla yapılan tarayıcı girişinde kullanıcı giriş formunda açıklama gördü.

Saha görevlerinde belgeye dayalı karar geçmişi açılabilir. Gizlilik onayı, yayın ve yayından kaldırma kararları bu provada üç ayrı kayıt olarak korundu. Yeni PostgreSQL migration’ı FieldMediaDecisionHistory izole kopyaya uygulandı ve EF model farkı bildirmedi. Tarihsel kararlara ilişkin eksik aktör veya belge bilgisi geriye dönük üretilmedi. Yeni karar kaydı bulunan ortamda geri dönüşte tablo ve dayanak belgeleri korunmalıdır. Release derlemesi 0 hata ve 4 uyarı verdi. Canlı dış gönderim, üretim geçişi ve gerçek cihaz kabulü açıktır.

### Faz 18 · Regresyon ve erişim kabulü güncellemesi

- İzole PostgreSQL ve gerçek yerel Chrome ile mevcut otomatik paket yeniden çalıştırıldı. Bağışçı kayıt ekranının test fixture'ında eksik `IConfiguration` kaydı nedeniyle bir regresyon bulundu; boş yapılandırma eklendi ve ilgili gerçek Blazor olay testi geçti. Gönderim sağlayıcısı yapılandırılmadığında herhangi bir davet olayının kuyruğa yazılmadığını, erişim kodunun tek kullanımlık olduğunu ve oturumun iptali sonrası erişim reddini doğrulayan bağımsız test eklendi.
- Güncel paket: **90/90 başarılı, 0 başarısız, 0 atlanan**. PostgreSQL ve Chrome senaryoları dahil; yalnız bu çalışma için oluşturulan iki geçici veritabanı kaldırıldı. Canlı veri, gerçek dış gönderim veya production deploy yapılmadı.
- Ürün adı gerilemesi nedeniyle kalan eski demo giriş fallback'i kaldırıldı; güncel kaynak ve dokümanlarda eski marka bulunmuyor. Mevcut veritabanındaki kullanıcı kayıtları değiştirilmedi.
- Solution derlemesi 0 hata, 28 uyarı. NuGet `--include-transitive --vulnerable` kontrolü web projesi için güvenlik açığı olan paket bildirmedi; test ve tasarım projesi derleme uyarıları takip listesinde kalmaktadır.
- Faz 18 tam pilot kabulü henüz açık: gerçek cihaz çevrimdışı/medya devamı, kapsamlı yeni modül kabul matrisi, Telegram HTTPS ve sağlayıcı yapılandırmaları, pilot dernek gerçek teslim testi ve üretim yedekleme/geçiş onayı gereklidir.

### Faz 18 · Güvenlik ve başlangıç hataları düzeltmesi

- NuGet tasarım/test bağımlılıklarında uyarı oluşturan kriptografi ve SQLite native paketleri güncellendi; gereksiz Blazor paket referansı ve kullanılmayan seed yardımcı fonksiyonu kaldırıldı. Sekiz projenin transitif paket denetimi artık güvenlik açığı bildirmiyor.
- Blazor oturum değişiminde eski tenant ve actor bağlamı geçersiz kılınıyor; çözülmekte olan eski oturum yeni bağlamı geri yükleyemiyor. Yeni regresyon testi oturum kapatıldıktan sonra önceki derneğin kayıtlarının okunamadığını doğruluyor. Tarayıcı para birimi seçimi ve yazdırma çağrılarında bağlantı/interop hataları yakalanıyor.
- Production varsayılanında seed ve otomatik migration kapalı; demo seed açıkça istense dahi Production tarafından reddediliyor. Bağlantı veya migration eksikse başlangıç duruyor. Development varsayılan davranışı korunuyor. EF tasarım zamanı bağlantısı `ConnectionStrings__PostgreSql` ortam değişkenini de destekliyor.
- İzole PostgreSQL ile üretim başlangıç provasında migration eksikliği ve demo seed reddedildi, migration tamamlandıktan sonra uygulama örnek hesap oluşturmadan HTTP isteği karşıladı. Debug ve Release çözüm derlemesi **0 hata, 0 uyarı**; PostgreSQL ve Chrome dahil **91/91 test başarılı, 0 atlanan**. Şema değişmedi; bu çalışma için oluşturulan geçici veritabanları kaldırıldı. Gerçek pilot/harici sağlayıcı doğrulaması ve production rollout açık kalıyor.

### Yerel kullanıcı kabulü · Aidat, sayfa başlıkları ve ilk sürüm

- Genel Bakış'ta aidat tahsilatı, bekleyen aynı aidat talebini tekrar oluşturmadan doğrudan ödeme mutabakatı formunu açıyor. Form ilgili tutarı, finans hesabı ve belge gereksinimlerini gösteriyor; yalnız doğrulanmış ödeme onayından sonra üye aidat durumu Paid oluyor. Eksik finans hesabı ve arşiv belgesi durumları kullanıcıya işlem adımıyla bildiriliyor.
- Tüm portal, modül, ayar ve giriş rotalarına anlamlı tarayıcı başlığı eklendi; ortak sayfa başlığının metin rengi açık/koyu tema için belirginleştirildi.
- Kullanıcı kararı: İlk sürümde eski kayıt incelemesi özelliği yoktur. İlgili kart, salt okunur API ve servis kaldırıldı. Mevcut örnek kayıtlar ve finansal bağlantılar silinmedi; arayüzde fiş/sicil bağlantısı olmayan kayıtlar bu şekilde adlandırılıyor.
- Derleme 0 hata ve 0 uyarı; **92/92 test başarılı**. İzole PostgreSQL ve gerçek Chrome üzerinde genel bakışta tahsilat düğmesi, iç sayfa başlıkları, ödeme formuna geçiş ve sentetik ödeme onayı ile tek mali kayıt doğrulandı.

### Kullanıcı kabulü · Depo hareketleri ve belge seçimi

- Ayni Yardımlar ekranında sevk miktarı, hedef/teslim alan, mevcut ve rezerve stok bilgileri içeren ortak kayıt formu kullanılıyor. Sevk kaydı, stok düşümü ve hareket geçmişi tek PostgreSQL işlemi içinde kaydediliyor; rezerve stoğun altında kalmaya izin verilmez. Ayrı `Depo Stok Hareketleri` tablosunda başlangıç bakiyesi, giriş ve sevk çıkışı, lot, depo, tutar öncesi/sonrası ve hedef gösteriliyor.
- `WarehouseStockMovements` additive migration mevcut stok miktarını başlangıç bakiyesi olarak kayıt eder, gerçekleşmemiş geçmiş sevk üretmez. Yeni stokların hareketleri otomatik oluşur; tenant ve stok bileşik FK ile ilişkilidir.
- Belge Arşivi ve 33 belge seçimi alanı ortak yükleme bileşeni kullanıyor: dosya seçme alanı, ad/boyut, otomatik başlık önerisi, Türkçe hata mesajları, 5 MB sınırı ve arşive kaydedilen belgenin doğrudan seçilmesi. Arşiv yazma yetkileri server tarafında değişmeden uygulanır.
- Gerçek PostgreSQL ve Chrome kabulü: stok girişi, hatalı sevk miktarı reddi, geçerli sevk, kalan bakiye/hareket sicili; ödeme formunda yeni belge yükleme, otomatik seçim ve mutabakat başarılı. **93/93 test başarılı**, derleme 0 hata/uyarı. Yerel demo DB 51 migration ile güncellendi; mevcut dört stok için başlangıç bakiyesi oluştu.

- Nakdi yardım ödeme incelemesinde boş/geçersiz belge seçimi artık teknik GUID hatası yerine Türkçe form doğrulaması verir; kayıt gönderilmez. Ortak zorunlu belge kimliği doğrulaması diğer ilgili formlara da uygulandı. Chrome kabulünde boş gönderim reddi, form içi belge yükleme ve seçilmesi, finans incelemesine gönderim, bekleyen mali kayıt ve UnderReview durumu doğrulandı. **94/94 test başarılı**, 0 hata/uyarı.

- Kullanıcı deneyimi: ortak kayıt diyalogları ve alan bölümleri tutarlı 14–18 px aralıklarla düzenlendi; iç içe belge seçiciler ve doğrudan form alanları artık birbirine yapışmıyor. Ödeme mutabakatı özet kartı, işlem durumu/tutarı, iki sütunlu ödeme bilgileri, ayrı kanıt ve referans bölümü, hesap yoksa eylemli uyarı ve mobil tek sütun düzeni kullanıyor. Ortak eylem düğmeleri interaktif bağlantı kurulana kadar tıklanabilir görünmüyor. Chrome masaüstü ve 390 px mobil aralık/taşma kontrolü ile ödeme uçtan uca doğrulandı. **94/94 test başarılı**, 0 hata/uyarı.

### Merkez ve Telegram saha görevlerinde grup ve proje görünümü

Plan incelemesinde hisse satırına güncel saha grubu eklendi. Yer değiştirirken uygun yerler grup adı, hayvan etiketi ve hisse numarasıyla sunuluyor. Telegram görev listesi aktif atamanın kurban grubunu veya kuyu aşamasının proje başlığını getiriyor. Personel grup veya proje içindeki görevden dosya yüklüyor. Genel faaliyet yüklemesi ayrı bir seçenek. Grup etiketi tarandığında o personelin ilgili görevleri açılabiliyor.

Web projesi sıfır hata ve uyarıyla derlendi. İzole gerçek PostgreSQL senaryosunda aktif grup ve üyelikten çıkma, atanmış personel, başka personel ve tenant reddi, plan satırında grup, kuyu projesi başlığı ve iki görev türünde dosya parçasının yinelenmesine rağmen tek yükleme kaydı doğrulandı. Medya testinin bitiş noktası sunucudaki işleme kuyruğudur. Sipariş ve tür kuralı için üç hedefli test geçti. Tarayıcı testleri hariç daha geniş koşuda 76 test geçti, dokuz portal/finans testi başarısız oldu. O koşuda atlanan PostgreSQL testi ayrıca çalıştırıldı ve geçti. Gerçek Telegram cihaz pilotu ve bağışçıya uçtan uca medya teslimi açık. Şema değişikliği yok. Geri dönüşte önceki uygulama ve Mini App varlıkları birlikte yüklenir.

### Kurban ve kuyu veri girişi

Kurban yönetiminde etkin kampanya üzerinden hisse kaydı veya hayvan ve grup sicili açılır. Su kuyusu projelerinde seçili onaylı projenin katkı formu, o projeye bağlı ürünleri ve proje para birimini kullanır. Tek kalem doğrudan kaydedilebilir. Sipariş oluşturulunca ödeme ve vekâlet işlemleri için sipariş detayı açılır. Telegram ana ekranı görev, etiket ve video girişlerini tek kart sırasında sunar.

Yerel doğrulamada web derlemesi ve üç sipariş/finansman testi geçti. Dernek oturumunda kurban ekranı ve kuyu paneli açıldı. Telegram HTML istemcisinde alt menü ve hedef ekranlar 320, 390 ve 1470 piksel genişlikte Chrome ile kontrol edildi. Bu arayüz değişikliği için yeni migration yoktur. Gerçek Telegram cihazından video yükleme bu kontrolün dışında kaldı.

### Hissedar, saha kaydı ve etiket

Kurban sicilinde bağışçı, vekâlet veren, tür, küpe, hayvandaki hisse sırası, grup, saha görevi onayı ve yayımlanan video sayısı birlikte izlenir. Kesinleşmiş eşleşmenin küpe ve sırası bağışçının portal kaydında da görünür. Her video alıcısı ayrı bağışçı kaydına bağlıdır. Kuyu panelinde projeye bağlı katkılar, tahsilat durumu ve yayımlanmış videolar izlenir. Erişim daveti mevcut doğrulanmış bağışçı kanalı ve gönderim altyapısını kullanır.

PostgreSQL migration `TrackingLabelShareAndWater` kişisel hisse ve proje etiketleri ekler. Eski etiketler geçerlidir. Yeni hedef tiplerinde etiket varsa geri dönüş öncesinde kayıtlar arşivlenmeli ve uzlaştırılmalıdır. Saha ve bağışçı bilgileri gerçek dış alıcılara gönderilmeden test edilmiştir.

### Proje ve etkinlik katılımı

Üye portalında katılım oturumdaki aktif üyeye kaydedilir. Üye, etkinliğe bağış yapmadan da katılabilir. Dernek yönetimindeki rapor katılım tarihlerini, kişi bazında onaylı ve bekleyen tutarları, bağışçı toplamlarını ve işlem geçmişini gösterir. Eski katılım sayacı korunur ve isimsiz geçmiş katılımlar ayrıca belirtilir.

PostgreSQL `MemberProjectAttendance` migration’ı üye ve etkinliği aynı derneğe bağlayan kayıt tablosunu ekler. Kapasite kontrolü ve tekil üye kaydı tek transaction içinde yapılır. Geri dönüşte tabloyu kaldırmadan önce yeni katılım kayıtları arşivlenmelidir. PostgreSQL testinde eşzamanlı iki katılım isteği, eski sayacın korunması, üye ve yönetici yetkileri, dernek izolasyonu ve bağışın rapora bekleyen tahsilat olarak yansıması doğrulandı. Yönetim raporu ile üye bağış formu yerel tarayıcıda açıldı.

### Ortak hayvanın planlanması ve saha teslimi

Kurban sicilinde otomatik plan, uyumlu hisseleri onaylı hayvanın boş yerlerine sıralar. Yönetici taslakta küpeyi ve hisse sıralarını kontrol edip düzenler. Ayrı onayı izleyen kesinleştirme her yeni hayvan için saha grubu ve taslak görev oluşturur. Dernek görevi saha personeline atar. Kuyu ekranında dernek aynı işlemi proje aşaması için yapar. Yayımlanan materyalin alıcıları yönetimde listelenir. Yetkili görevli doğrulanmış kanaldan erişim davetini ayrıca başlatabilir.

PostgreSQL senaryosunda beş bağışçının hisseleri yedi kişilik tek hayvana planlandı. Kesinleştirme tekrarında tek görev kaldı. Atanmış personelin listesi ve yayımlanmış medyanın beş hak sahibiyle eşleşmesi doğrulandı. Bu değişiklik yeni migration gerektirmiyor. Sürüm geri alınırsa kesinleşmiş planlar, saha görevleri ve erişim kayıtları korunmalıdır.

Kurban Yönetimi ekranındaki **Hisseleri otomatik grupla** komutu, kaydedilen sabit hisselerden küpe seçilmeden de taslak gruplar oluşturur. Ürün ve kayıttaki kapasite aynı olan hisseler birlikte planlanır. Geçmişte birim kimliği hazırlanmamış uygun siparişler ilk plan sırasında tamamlanır. Grup üyeliği planla birlikte saklanır. Tahsilat, vekâlet ve küpe hazır olduğunda **Bekleyen gruplara küpe ata** komutu aynı grup üyelerini tek hayvana bağlar. Saha görevi için ayrı plan onayı ve kesinleştirme gerekir.

`CampaignDraftShareGroups` migration’ı mevcut plan satırlarına boş bırakılabilen taslak grup numarasını ekler. Önceki planlar açılabilir. Migration geri alınmadan önce yeni taslak üyelikleri korunmalıdır.

Kurban Organizasyonu ekranında doğrudan bağışçı kayıtları ve Grup yönetimi ayrı sekmelerde çalışır. Grup yönetiminin panosu bekleyen hisseleri, açık grupları ve dolu grupları gösterir. Liste görünümü aynı veriyi tablo olarak sunar. Yönetici grup adı, tür ve kapasiteyi girer, ardından her bağışçı kaydından kaç hisse alınacağını seçer. Bir kayıt birden fazla gruba bölünebilir. Bu manuel gruplar yerel pay planlaması içindir. Mevcut saha operasyonlarının bağlı olduğu sicil, görev ve yayın ilişkileri ayrı işlevlerdir.

`QurbaniManualShareGroups` migration’ı grup ile numaralı hisse üyeliği tablolarını ekler. Bir hisse aynı anda tek gruba atanır. Geri dönüş öncesinde grup üyelikleri arşivlenmelidir.

## Kurban tahsilatı ve saha bağlantısı

**29 Aralık 2026 · Düzeltme.** Sistem artık aynı bağışta ikinci bir hareket, farklı bir üye veya uyumsuz ödeme hesabı bulduğunda bütün grubun saha aktarımını durduruyor. Düzeltme öncesindeki üç hatalı denemenin her birinde iki sipariş, iki rezervasyon, üç hisse ve 300 TL kampanya geliri oluştu. Mevcut kayıtlar için [salt okunur mali kontrol](DATABASE.md#saha-bağlantısı-öncesi-mali-kontrol) kullanılabilir. Üretim kayıtları taranmadı. Etkilenen gerçek bağış sayısı bilinmiyor.

### Doğrulanan iş akışı

- `AidProjectService.cs`, `QurbaniFieldService.cs`, `FinanceService.cs` ve `ShareLifecycle.cs` doğrudan belgeyi, numaralı payları ve sipariş ödemesini ilişkilendiriyor. `QurbaniSection.razor` ve `QurbaniGroupsPanel.razor` üzerinden **Saha Bağlantısını İncele** ile gruba bağlı belgeler birlikte kontrol ediliyor. Bağlantı, vekâlet ve plan onayı ayrı adımlardır.
- `CampaignAllocationService.cs`, `FieldTaskService.cs` ve `DonorActivityService.cs` kesinleşen hisse sıralarını yönetim, atanmış personel ve bağışçı kapsamlarında sunuyor. Güncel çağrılar ve yanıt alanları [API sözleşmesinde](API.md#doğrudan-kurban-bağışından-saha-siparişine) yer alıyor.
- .NET 11 Debug derlemesi 0 hata ve 0 uyarıyla tamamlandı. Son koşuda **117 testin tamamı geçti**. Bunların 104'ü birim ve servis testleri, 12'si Chrome tarayıcı testleri, biri çok adımlı PostgreSQL migration ve eşzamanlılık testidir. Atlanan test yok. `QurbaniDistributionTests`, `QurbaniBrowserTests` ve `CampaignProviderTests` iki belgede 300 TL ve üç hissenin korunmasını, eşzamanlı tekrarı, eksik kapasitede geri almayı, vekâlet iptalini ve diğer hissedar bilgilerinin gizliliğini kapsıyor.
- PostgreSQL 18'de boş veritabanına 64 migration uygulandı. `CampaignCatalog` sürümüne dönüş ve güncel sürüme tekrar yükseltme geçti. Bu bağlantı mevcut şemayı kullanıyor. Zincirin sonundaki `TenantDocumentPrintTemplates` ayrı bir yazdırma ayarı değişikliğidir.
- Tek yerel ölçümde 5.000 hisse için taslak ve önizleme 621 ms, onay, kesinleştirme ve tekrar toplamı 584 ms, sicil sorgusu 161 ms, saha atamaları sorgusu 134 ms sürdü. Bu süreler üretim hedefi belirlemek için yeterli değildir.
- Ayrı HTTP kontrolünde `GET /api/v1/donor/me` üye oturumunda 200, oturumsuz ve dernek yöneticisi isteklerinde 401 döndürdü. Üye yanıtında 100,01 TL belgenin ilk iki payı 66,68 TL olarak göründü. Siparişe bağlanan 200 TL belge doğrudan kayıtlarda tekrar etmedi. Bulunmayan kanıt isteği 404 döndürdü.

### Mali hareket kabul testleri

`QurbaniDistributionTests` ve `CampaignProviderTests` aynı dokuz koşulu SQLite ve gerçek PostgreSQL üzerinde çalıştırır. 200 TL ve 100 TL tutarlı iki bağışın ilk grupta birer hissesi bulunur. İlk bağışın kalan hissesi ikinci gruptadır. Geçerli önizlemeden sonra başka bir oturum ilk bağışın mali hareketini değiştirir. Test hem diğer belgeden alınan yeni önizlemeyi hem de önceki önizlemeyle yapılan `LinkAsync` çağrısını denetler.

| Koşul | Sonuç |
|---|---|
| Aynı dernek ve aynı bağışa bağlı ikinci bir bekleyen hareket | İki grup da incelemeye ayrıldı. |
| Hareketin üye kimliği başka bir üyeye ait | Aktarım reddedildi. Üye alanı boş olan geçerli kayıt kabul edildi. |
| Ödeme hesabı metni farklı, finans hesabı kimliği farklı veya tüm referanslar başka bir derneğin hesabını gösteriyor (üç koşu) | Her üçünde de aktarım reddedildi. |
| Ödeme kanıtı eksik veya ödeme referansı farklı (iki koşu) | İkisinde de aktarım reddedildi. |
| Uyumlu kayıt veya yalnız başka dernekte ek hareket (iki koşu) | İkisinde de iki sipariş oluştu. |

Yedi geçersiz durumda sipariş, ödeme bağlantısı, rezervasyon, hisse veya kampanya geliri oluşmadı. İki bağış ve dört yevmiye satırı korundu. Sorunlu kayıt bağışçı görünümünden ve doğrudan hisse toplamından çıkarıldı. `QurbaniIssue` ile ortak mali kontrolün uygulanması yeni migration gerektirmedi. Önceden kaydedilmiş siparişler ve mali hareketler otomatik değiştirilmedi.

`QurbaniBrowserTests.SecondCashMovementRequiresReviewInQurbaniAndDonationDetails` mobil Chrome'da ikinci hareketi olan kaydın iki ekranda da uyarı verdiğini, saha bağlantısı ve dekont eylemlerinin sunulmadığını doğruladı. İlk tam koşuda ayrı bir üç hisse testinde grup kaydedildiği halde pencerenin kapanması zaman aşımına uğradı. Test ve uygulama değiştirilmeden yeni veritabanlarıyla tekrarlanan tam koşu geçti.

**Pilot ve geri dönüş.** Canlı gönderim, gerçek Telegram cihazında kesintili yükleme, davetin gerçek alıcıya teslimi ve üretim geçişi bu koşuda sınanmadı. Geri dönüşte yeni bağlantılar durdurulur. Dernek bazında bağış, hareket, sipariş, hisse, görev ve net tutarlar uzlaştırılır. Önceden bağlanmış belgelerin eski sürümde iki kez sayılma riski vardır. İlgili kayıtlar korunur ve mali düzeltmeler yetkili süreçle yürütülür.

### 29 Aralık 2026 · Portal ve iş süreçleri regresyonu

Kapsam, geliştirilmiş modüllerdeki iş akışları ile sınırlıdır. Yeni faz veya canlı geçiş yapılmadı. [Süreç bazlı bulgular](ANALYSIS.md#üç-portalda-süreç-denetimi--29-aralık-2026) ve [güncel servis sözleşmeleri](API.md#portal-komutları-ve-ödeme-kontrolleri--29-aralık-2026) ayrıca kaydedildi.

| Değişiklik alanı | Dosyalar |
| --- | --- |
| Ödeme, fiş, ekstre ve sipariş | `Finance.cs`, `ServiceCommon.cs`, `FinanceService.cs`, `AccountingService.cs`, `CampaignOrderService.cs` |
| Sosyal, nakdi, ayni yardım ve kurban | `AidProjectService.cs`, `InventorySection.razor`, `SocialAidSection.razor` |
| Bağış, kampanya ve ödeme ekranları | `PaymentReconciliationDialog.razor`, `CashflowSection.razor`, `DonationsSection.razor`, `DonationRegistrationDialog.razor`, `CampaignsSection.razor`, `CampaignOperationsSection.razor`, `CampaignOrdersSection.razor`, `OrderProxySection.razor`, `QurbaniSection.razor` |
| Yetki ve görevler | `TeamService.cs`, `DigitalEnterpriseService.cs`, `OrganizationProfileService.cs`, `EnterpriseSection.razor`, `Dernek.Web/Program.cs` |
| Regresyon testleri | `ServiceFlowTests.cs`, `CampaignOrderTests.cs`, `CampaignProviderTests.cs`, `CampaignBrowserTests.cs`, `OrderBrowserTests.cs`, `QurbaniBrowserTests.cs`, `MemberRegistrationUiTests.cs`, `QurbaniDistributionTests.cs` |

**Kabul kapsamı**

- İlk 13 yeni hata senaryosu önceki sürümde başarısız oldu. Düzeltmelerden sonra bu senaryoları içeren 44 servis kontrolü geçti. Ek kontroller geçersiz onay, yetki değişikliği, mükerrer sevk, sorumlu atama, dönem kapama, kampanya izin tarihleri, iptal ve iadeyi kapsar.
- İzole PostgreSQL üzerinde sıfırdan 64 mevcut migration uygulandı. Şema değişmedi. Üretim verisine migration, seed veya geçmiş kayıt güncellemesi yapılmadı.
- PostgreSQL üzerinde aynı komutla iki eşzamanlı sevk, iki teslimat onayı ve iki görev tamamlama sınandı. Amaç her biri için tek durum değişikliği ve tek denetim kaydıdır.
- Chrome ve Playwright ile 1440 × 960 ve 390 × 844 ekranlarında 94 sayfa açılış kontrolü geçti. Üye, dernek ve platform yöneticisi oturumları ayrıdır. Mobil kampanya belgesi ve kapanış, stok sevki ve süresi geçmiş lot, yardım belgesi yükleme, bağışçı, sipariş, kurban, vekâlet ve yerel saha senaryolarında işlem sonuçları ayrıca kontrol edildi.

**Yük altında gözlem.** Tarayıcıların aynı test derneğini eşzamanlı değiştirdiği ve ağır servis testleriyle yarıştığı koşuda dört mobil süre aşımı, bir EF Core oturum çakışması ve sunucuda işlem gecikmesi görüldü. Kampanya, vekâlet ve saha okumalarında bağımsız servis kapsamları kullanıldı. Sipariş ve saha kayıtlarının sonucu arka plandaki liste yenilemesinden ayrıldı. Ortak veriyi değiştiren üç tarayıcı sınıfı aynı xUnit koleksiyonunda sıralı çalışır. Bekleme eşikleri değiştirilmedi. Çok kullanıcılı tarayıcı yükü için kapasite garantisi verilmez.

**İlk doğrulama.** Debug derlemesi 0 hata ve 0 uyarıyla tamamlandı. Toplam 135 test geçti, atlanan test yok. Bu sayıya 13 gerçek tarayıcı testi ve PostgreSQL sağlayıcı testi dahildir. PostgreSQL testinde 5.000 hisselik taslak, önizleme, onay, kesinleştirme, komut tekrarı, liste ve saha atamaları çalıştırıldı. Ardından mobil sipariş, rezervasyon ve vekâlet, idari kural, kurban grubunun sahaya aktarımı senaryoları dört bağımsız tarayıcı oturumunda aynı anda tekrar çalıştırıldı. Dördü de geçti. Son iki koşunun sunucu günlüklerinde hata yoktu. Bu ikinci kontrol 135 test sayısına yeniden eklenmedi.

**Kalan kabul ve geri dönüş**

Gerçek Telegram cihazı, kesintili ağda çevrimdışı yükleme, gerçek ödeme sağlayıcısı, davet teslimi ve canlı yetki dağılımı kurum pilotu gerektirir. Gerçek dış gönderim veya üretim dağıtımı yapılmadı. Geri dönüş için önce etkilenen onay ve sevkleri durdurun. Uygulama sürümünü geri alırken tamamlanmış hareketleri, belge bağlantılarını ve denetim kayıtlarını koruyun. Dönem farklarını yetkili mutabakatla çözün. Yeni migration olmadığından şema geri alma adımı yoktur.

### Platform ve nakit defteri ek teslimi · 29 Aralık 2026

| Alan | Değişen dosyalar | Sonuç |
| --- | --- | --- |
| Yetki ve raporlama | `AccessManagementService.cs`, `AdminService.cs`, `FinanceService.cs`, `Dtos.cs` | Aktif platform rolü kontrol edilir. Dernek durum komutu hedef durumla çalışır. Aylık girişler ve nakit bakiyesi belgeli tutarlara dayanır. |
| Yönetim ve yönlendirme | `AdminPortal.razor`, `AdminDonationsSection.razor`, `AdminDonorsSection.razor`, `Landing.razor`, `TenantContextInitializer.cs`, `Dernek.Web/Program.cs` | Genel istatistikler oturumla sınırlanır. Yöneticinin seçtiği bekleyen ödeme, ilgili derneğin finans ekranında incelemeye açılır. |
| Dernek ekranları | `DernekPortal.razor`, `CashflowSection.razor`, `OverviewSection.razor`, `PaymentReconciliationDialog.razor` | Eksik belge ve tutar için uyarı, satır işareti ve inceleme filtresi eklendi. Hızlı gezinmede ve geciken sorgularda eski ödeme bilgilerinin yeni forma taşınması önlendi. |
| Testler | `ServiceFlowTests.cs`, `CampaignBrowserTests.cs` | Platform rolü ve devre dışı hesap, durum tekrarı, aylık fon hacmi, hatalı tutarlar, belge eksikliği, ödeme inceleme bağlantısı ve para birimi filtreleri sınandı. |

**Kapsam.** Veritabanı şeması değişmedi. Canlı sistemde dağıtım, veri düzeltme veya dış gönderim yapılmadı. Aynı dönemin önceki sürümle karşılaştırılmasında belgesiz eski hareketler nedeniyle tutar farkı olabilir. Geri dönüş için uygulama sürümü geri alınabilir. Defter ve denetim geçmişine dokunulmamalı, bu sırada eksik kayıtlar yetkili ekip tarafından ayrı incelenmelidir.

**Ek tarayıcı kontrolleri.** 1440 × 960 ve 390 × 844 ekranlarında yönetici oturumu açıldı ve yönetim ekranları art arda yenilendi. Oturumsuz geçişte 403, eski hareket bağlantısında yönetim listesine dönüş, geçerli harekette aynı ödeme kimliği ile inceleme formunun açılması denetlendi. Onay yapılmadı. Dernek genel bakışından nakit defterine geçiş, yalnız inceleme gerekenleri gösteren filtrenin açılıp kapatılması ve ayarlarda USD seçildikten sonra sayfa yenilendiğinde özetin USD ile sınırlı kalması iki genişlikte geçti. Bunlar ayrıca toplam test sayısına eklenmedi.

**Son doğrulama.** Debug derlemesi 0 hata ve 0 uyarıyla tamamlandı. 139 testin tamamı geçti. Atlanan test yok. Bu sayıya Chrome üzerinde çalışan 14 tarayıcı testi ve gerçek PostgreSQL üzerinde 5.000 hisselik planlama senaryosu dahildir. İki yeni test veritabanında 64 mevcut migration doğrulandı. Boş veritabanında ilk migration öncesi geçmiş tablosunu arayan EF Core sorgusu ilk kurulum günlüğünde yer aldı. Kurulum sonrasında uygulama hatası kaydedilmedi. Son sürümde 47 sayfanın iki genişlikteki 94 açılış kontrolü de geçti. Bu kontroller her sayfanın tüm düğmelerini, her personel profilini veya canlı yük kapasitesini kapsamaz.

### Faz 18 · Oturum, saha senkronizasyonu ve geri yükleme provası · 29 Aralık 2026

**Kapsam.** Bu tur mevcut iş akışlarını ve pilot öncesi denetimleri kapsar. Yeni veritabanı migration’ı yoktur. Gerçek kurum verisi, üretim servisi veya harici alıcı kullanılmadı.

| Alan | Başlıca dosyalar | Sonuç |
| --- | --- | --- |
| Oturum ve erişim | `Program.cs`, `AuthService.cs`, `AccessManagementService.cs`, `DernekDbSeeder.cs`, `LoginForm.razor`, giriş sayfaları, `PortalShell.razor`, `AdminPortal.razor`, `DernekPortal.razor` | Giriş, çıkış ve dernek geçişlerinde form kontrolü, etkin hesap ve dernek doğrulaması, yerel örnek hesap ayrımı ve hazır olma kontrolü eklendi. |
| Stok | `InventorySection.razor`, `CampaignBrowserTests.cs` | Sayfa kapatılırken süren sorguların bağlantı hatası vermemesi için stok işlemleri kendi veri erişim kapsamını kullanır. Stok ve hareket listeleri birlikte güncellenir. |
| Sipariş ve vekâlet | `CampaignOrdersSection.razor`, `OrderBrowserTests.cs` | İlk ödeme tıklamasını engelleyen zamanlama hatası giderildi. Yeni kurban siparişindeki iki birimin otomatik oluşturulması, tekrar hazırlamanın engellenmesi ve rezervasyondan vekâlete geçiş denetlenir. |
| Saha ve medya | `FieldStaffService.cs`, `FieldMediaService.cs`, `field.js`, `miniapp.html`, `worker.js` | Davet doğrulaması ve işlem tarihleri ayrıldı. Göreve, ekibe ve derneğe bağlı erişim kontrolü sıkılaştırıldı. Yarım yükleme ve tekrar deneme akışı yenilendi. |
| Dış kanallar | `DonorInvitationDelivery.cs`, `TelegramService.cs`, `TelegramService.Field.cs`, `TelegramSettingsSection.razor` | İletişim izni ve alıcı tekrar doğrulanır. Telegram menüsü ve bağlantı durumunda sağlayıcı cevabı denetlenir. |
| Test ve kurulum | `FieldBrowserTests.cs`, kampanya ve kurban tarayıcı testleri, `CampaignProviderTests.cs`, `TenantIsolationTests.cs`, `DonorPhaseTests.cs`, `ErpLogicTests.cs`, `Dernek.Tests.csproj`, `provider-tests.yml`, `README.md` | Test ortamı FFmpeg ve HTTP hazır olma kontrolü kullanır. Sekiz proje için doğrudan ve geçişli NuGet paketlerinin taramasında güncellemeden sonra uyarı raporlanmadı. |

**Yerel prova sonuçları**

- Yalıtılmış PostgreSQL veritabanının yedeği boş bir veritabanına geri yüklendi. Uygulama yeniden başlatılmadan önce 105 tablonun satır sayıları kaynakla aynıydı. Bu kontrol içeriklerin bayt düzeyinde karşılaştırmasını ve üretim anahtarlarının kurtarılmasını kapsamaz.
- Yerel HTTPS üzerinde Production ayarlarıyla örnek hesap içeren veritabanı reddedildi. Geri yüklenen ayrı test veritabanında temel yönetici kayıtları eksikken hazır olma kontrolü 503, geçici hesaplar tanımlandıktan sonra 204 verdi. Üç portalda örnek giriş kapalıydı ve doğrulama alanı eksik formlar reddedildi.
- Sekiz ayrı çerez oturumuyla yönetim, finans, kampanya ve bağış sayfalarına 64 istek yapıldı. Bu yerel koşuda istek sürelerinin yüzde 95’i 113 ms civarında veya altındaydı. En uzun süre 130 ms oldu. Hesap devre dışı kaldığında sekiz oturumun tamamı sonraki HTTP isteğinde girişe yönlendirildi. Bu ölçüm canlı kapasite tahmini değildir.
- Saha provasında geçici, imzalı bir test kimliğiyle davetin tekrar kullanılması ve görevlerin erken okunması engellendi. Tarayıcının ağı kapatılarak görev kabulü ve PNG sıraya alındı. Sayfa yenilendiğinde ikisi de korundu. Bağlantı dönünce tek görev olayı üretildi. FFmpeg sonrası tek dosya incelemeye ulaştı ve geçici parçalar kaldırıldı. Yetki iptalinde bekleyen yeni komut işlenmedi.
- Üç portalın 47 sayfası 1440 × 960 ve 390 × 844 boyutlarında açıldı. İlk taramada 94 açılışın 93’ü geçti. Yönetici banka ekranı masaüstünde bir kez zaman aşımına uğradı. Bu sayfanın iki boyutta üçer tekrarının tamamı geçti. Kontrol sayfa içeriği, taşma, istemci hatası ve yönlendirmeyi kapsadı. Her düğme veya cihaz sınanmadı.
- İlk başarılı test koşusu kapanırken EF Core, kapatılmış bir veri bağlamında devam eden sorgu bildirdi. Stok ekranındaki değişiklikten sonra iki genişlikte altışar hızlı yenileme yapıldı ve stok hareketleri açıldı. Bu provada istemci veya sunucu hatası kaydedilmedi.

**Pilot için açık koşullar.** Yetkili kurumla gerçek rol dağılımı, geçmiş mali belgeler, izinler ve mutabakat kontrol edilmelidir. Banka veya POS ile otomatik tahsilat için onaylanmış sağlayıcı ve test ortamı gerekir. Belgeli manuel mutabakat korunur. Gerçek Telegram botu ile HTTPS ve webhook kurulumu, iOS ve Android’de kesintili yükleme, SMS ve e-posta teslimi, canlı yük hedefi ve geri dönüş süresi bu provada doğrulanmadı.

**Geri dönüş.** Yeni işlemleri durdurun. Sıradaki görevleri, davetleri ve mali kayıtları dernek bazında kontrol edin. Önceki uygulama sürümüne dönüşte sunucuyu ve Mini App dosyalarını birlikte sürümleyin. Cihaz kuyruğunu incelemeden tarayıcı verisini temizlemeyin. Geliştirme hesaplarını üretimde açmayın. Data Protection anahtarlarını, mali ve denetim geçmişini koruyun. Bu değişiklikler için şema geri alma işlemi gerekmez.

**Son doğrulama.** Release derlemesi 0 hata ve 0 uyarı ile tamamlandı. 141 testin tamamı geçti. Atlanan test yok. Bunların 15’i tarayıcı testidir. İki PostgreSQL veritabanında 64 mevcut migration doğrulandı. 5.000 hisselik senaryoda taslak, onay, kayıt, tekrar gönderim, liste ve saha atamaları geçti. Son koşuda test sunucusu kapandıktan sonra da uygulama günlüğünde hata kaydı yoktu.
