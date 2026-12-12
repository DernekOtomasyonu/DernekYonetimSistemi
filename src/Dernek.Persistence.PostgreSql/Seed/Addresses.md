# Ortak adres sicili

Türkiye için Yapı.Net’in 25 Kasım 2026 tarihli TKGM MAKS arşivi kullanılır. Ülke adlarının Türkçe ve İngilizce karşılıkları Yapı.Net ülke kataloğundan alınır. Adres seçimleri kaynak UUID’lerini ve her üst kayıtla olan ilişkiyi kullanır. Seed paketleri ad, kimlik ve ilişkileri içerir. Kaynağın harita geometrileri seçim ekranlarında kullanılmaz.

PostgreSQL migration’ından sonra uygulama ilk açılışta `AddressSeed` paketlerini tek transaction içinde COPY ile yükler. Her parçanın SHA-256 özeti ve toplam kayıt sayısı kontrol edilir. Sürüm kaydı transaction sonunda yazılır. Yeniden başlatıldığında aynı sürüm atlanır. İşlem örnek veri ayarından bağımsızdır.

`/admin/addresses` ekranında ülke ve üst konum seçilerek kayıtlar incelenir veya yeni alt konum eklenir. MAKS kaynağında yanıt alınamayan üst konumların listesi paket manifestinin `unavailableParents` alanındadır.

Aynı kaynak arşivinden paketleri tekrar üretmek için aşağıdaki komutu boş bir çıktı diziniyle çalıştırın. Yeni bir arşivi yayımlarken sürüm kimliği ve mevcut yönetici eklemeleri için yükseltme işlemi ayrıca tanımlanmalıdır.

```sh
python3 tools/build-address-seed.py /Users/ersanyakit/Desktop/yapi/data/turkiye/maks/indirme.sqlite /tmp/codex/address-seed
```

### Uluslararası idari bölümler

Türkiye dışındaki birinci ve ikinci idari düzeyler [GeoNames](https://www.geonames.org/) verisinden alınır ([CC BY 4.0](https://creativecommons.org/licenses/by/4.0/)). [Veri dizinindeki](https://download.geonames.org/export/dump/) admin1CodesASCII.txt ve admin2Codes.txt dosyaları ülke kodu ve üst bölge koduyla eşleştirilir. Yalnızca ülke sicilinde ve üst düzey listesinde karşılığı olan kayıtlar eklenir. İdari düzeylerin kapsamı ülkeye göre değişir.

Paketi üretmek için `python3 tools/build-global-address-seed.py KAYNAK_DIZINI src/Dernek.Persistence.PostgreSql/Seed/Addresses/global-admin.json.gz` çalıştırılır. Paket güncellenirken seed revizyonu da artırılır.
