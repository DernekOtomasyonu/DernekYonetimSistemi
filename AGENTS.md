# Dernek ERP geliştirme kuralları

## Genel ve geçerli geliştirme aşaması

- Yardım operasyonlarını mevcut Kampanyalar, Bağışlar, Kurban ve Projeler modüllerinin işlevleri olarak geliştir. Mevcut menüleri, portal oturumlarını, servisleri ve tasarım standardını kullan.

- Mevcut mimariyi koru: .NET/Blazor/EF Core, ortak servisler ve bileşenler. Modüler monolit, mevcut altyapı tekrar kullanılmalı; gereksiz dosya ve paralel framework oluşturma.
- Yardım operasyonlarının tasarım sözleşmeleri `docs/aid-operations/ANALYSIS.md`, `ARCHITECTURE.md`, `DATABASE.md`, `API.md`, `DEVELOPMENT-PLAN.md` altında. Tasarımın kullanıcı tarafından onaylanmasına kadar **uygulama kodu veya migration geliştirmeye başlama**. Sonrasında yalnız onaylanmış sıradaki fazı geliştir; bir modülü gerçekten tamamlamadan sonraki faza geçme.
- Kullanıcı açıkça kodlama istemedikçe analiz/doküman kapsamı dışında mevcut dosya, veri veya çalışır servisi değiştirme. Kapsam değişikliklerini belirt.
- Temporary dosya/klasör/script/log yalnız `/tmp/codex` altında oluşturulabilir. Proje klasörüne geçici dosya bırakma. Server (62.129.141.141) üzerinde de yalnız `/tmp/codex` altında geçici dosya oluştur. Kalıcı kaynak dosyalar, migration ve istenen dokümanlar temp değildir.

## Mimari ve veri

- Tekrar kod üretme; mevcut ERP Donor, Campaign, ProjectEvent, Finance, CRM, Team, Evidence, Telegram ve Audit altyapısını güvenli biçimde kullan. Operasyon kayıtlarını mevcut mali sicile bağla.
- Multi-tenant izolasyonu: actor/tenant scope server doğrulaması, explicit tenant predicate ve composite FK; tenant null ve yetkisiz scope fail-closed. Nesne sahipliği, atanmış saha görevi ve role/grant izinlerini her sorgu/komutta doğrula. UI gizleme tek başına yetki değil.
- Bütün state geçişleri gerçek servis komutu, transaction, concurrency/unique/check constraint, idempotency ve audit ile. Harici servis çağrıları DB transaction dışında outbox ile yürütülür.
- Finansal kayıtları silme veya sessizce düzenleme; ters kayıt/düzeltme oluştur. Ödeme teyitsiz paid sayılmaz. Plan taslağı → ayrı onay → yeniden kontrol ve commit. Uygunluk, fiziksel saha güvenliği ve mevzuat/dinî değerlendirme yetkililerce belgelenir; yazılım kendi başına fiziki işlem yönlendirmez.
- Yeni modelde standart veri tipleri; yalnız PostgreSQL migration üret ve gerçek PostgreSQL üzerinde test et. SQL Server desteği kullanıcı kararıyla kaldırılmıştır. Mevcut gerçek veriye destructive migration/seed uygulama. Legacy belirsiz kayıtları raporla, veri uydurma.
- UTC tarih, para decimal; kodlar, enum ve route İngilizce (Türkçe açıklama yorumları); TR/EN dil desteği ve yerel tarih/para gösterimi dikkate al.

## UI, API ve operasyon

- Mevcut portal ve ortak UiGrid, UiDialog/RecordFormDialog, UiSwitch ve UiRichTextEditor kullan. Uzun metinlerde textarea yok; adres/CSV gibi yapısal veri uygun ayrı giriş/dosya yükleme ile. Light/dark, mobil, erişilebilirliği koru; alert'ler toast standardına uygun.
- Gerçek DB ve API/ortak application servis entegrasyonu; UI'da bütün buton, form, arama, filtre, kaydet ve hata durumları çalışmalı. Mock demo üretme. Harici entegrasyon gerçek kurulmadan aktif/teslim edildi gösterme.
- Telegram token, parolalar ve gizli anahtarları kaynak koda, tarayıcıya, doküman, log veya test çıktısına yazma. Telegram initData server-side doğrulama, verified staff identity ve assignment scope gerekli. Dosyaları private storage, type/size/hash ve privacy review ile koru.
- Offline işlemler idempotent command queue; server ack olmadan definitive başarı gösterme. Finans/izin/onay offline kabul edilmez. Hatalı/eksik operasyonları issue listesinde görünür kıl.
- Kritik işlemleri audit log ile kaydet; PII/token loglama yok. Mevzuat, KVKK, izin ve resmî bildirimlerde gerçekte yapılmış işlemlerle hazırlık kaydını ayır; hukuk uzmanı/ilgili kurum onayı yerine geçme.

## Test ve teslim

- Her modül için unit, integration, tenant isolation, authorization, concurrency/idempotency, gerçek PostgreSQL migration testleri. API sözleşmelerini dokümante et ve test et. UI event/route, mobil/Telegram gerçek istemci pilot ve ağ kopması doğrulaması.
- Testleri çalıştır ve hataları düzelt. İlgili mevcut özelliklerde regression kontrolü yap. Mock yalnız harici servis hatalarını simüle eden test fixture olarak kullanılabilir.
- Faz sonunda yapılan iş, değişen dosyalar, DB migration, API ve UI, test sonuçları, eksik işler, risk/rollback ile dokümanları güncelle. Yetki/credential/altyapı eksikliği varsa gerçek durumu bildir. Canlı dış gönderim, production deployment ve geri dönülemez işlemler için gerekli izinleri doğrula.
