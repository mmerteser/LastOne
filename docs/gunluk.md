# Geliştirme günlüğü

Her kilometre taşında: tarih, ne yapıldı, ölçülen rakamlar, yapay zekânın hızlandırdığı ve düzeltme gereken yerler.

## 2026-12-12 · orkestratör

- Repo açıldı: çalışma kuralları (`CLAUDE.md`), README taslağı.

## 2026-12-12 · Kilometre taşı 1: çekirdek

**Ne yapıldı**

- Alan modeli (`LastOne.Domain`): `StockItem` aggregate'i (eldeki, rezerve, sürüm), dört alan olayı, `SafetyStock`.
- Ortak uygulama kodu (`LastOne.Application`): sipariş girişi `OrderIntakeHandler` üç açık adıma bölündü
  (hazırla, yaz, doğrudan yayınla) ki simülasyon adımların arasına zaman koyabilsin; `OutboxRelay`; inbox denetimi;
  `InMemoryMerkezStore`.
- Senaryo koşucusu (`LastOne.Simulation`): sanal saat, adlı tohumlu rastgele akışlar, üç pazaryeri, Merkez (aynı anda 8
  istek), taşıyıcı; dört arıza (taşıyıcı durur, mesaj çoğalır, gecikme, Merkez çöker); güvenlik stoğu.
- Kaydedici (`tools/LastOne.Recorder`): 50 kayıt (5 katman × 5 arıza × güvenlik stoğu açık/kapalı) ve 40 tohum
  ortalamaları.
- ADR 0001–0006.

**Ölçülenler**

- 47 test, hepsi yeşil, 1,7 sn. Katman iddiaları 40 tohumda sınanıyor.
- 50 kayıt toplam 804 KiB (en büyüğü gzip ile 2,4 KiB'a iniyor), dizin 31 KiB; kaydedicinin bütün tabloları
  üretmesi 3,7 sn.
- Tohum 42, arızasız: katman 0'da 15 onay, 10 fazla satış; katman 1'de 5; katman 2–4'te 0. 40 tohum ortalaması 10,0 /
  4,9 / 0 / 0 / 0.
- Taşıyıcı 8 sn kapalıyken katman 2: fazla satış 0 ama 16 iptal ve 4 kaçan satış (40 tohum ortalaması 14,5 iptal,
  4,2 kaçan). Katman 3 ve 4: sıfır iptal, sıfır kaçan, en kötü gecikme 8,2 sn (güvenilir, ama hızlı değil).
- Mesaj çoğalınca katman 3'te kaçan satış ortalaması 1,2, katman 4'te 0.
- Merkez çökünce katman 1, katman 0'dan kötü (40 tohumda 15,8'e karşı 10,1 fazla satış): Merkez toparlanırken yayınladığı
  geç stok olayları pazaryerlerinin yerel düşümlerini siliyor ve satışı yeniden açıyor. Beklemediğim, ama gerçek bir
  davranış; arayüzde anlatılacak.

**Yapay zekâ nerede hızlandırdı, nerede düzeltme gerekti**

- Hızlandırdı: simülasyon iskeleti, testler ve kaydedici ilk denemede derlendi; 47 testin hepsi ilk koşuda geçti.
- Düzeltme gerekti:
  - İlk modelde Merkez'in "karşılayamam" kararı, sipariş daha önce "kaydedildi" yanıtı aldıysa yok sayılıyordu; çoğalan
    mesajın zararı görünmüyordu. Satıcının iptali artık onaylı siparişi de iptal ediyor.
  - "Kaçan satış" ilk tanımda reddedilen siparişe ayrılmış birimi satılmış sayıyordu; tanım "sonunda onaylı kalan"
    olarak düzeltildi (ADR 0005).
  - 1,5 sn'lik ani yükte güvenlik stoğu hiç satış kaçırmıyordu: bu bir hata değil, ölçümün kendisi. İddianın öbür yarısı
    için yayılmış talep ölçüsü eklendi (ADR 0006).
  - Taşıyıcı kesintisi 150. ms'de başlayınca çoğu rezervasyon kesintiden önce bitiyordu; 60. ms'ye çekildi.
  - .NET 10 SDK'da xUnit v3 için `global.json`'da Microsoft.Testing.Platform seçmek gerekti.

## 2026-12-12 · Kilometre taşı 2: canlı API

**Ne yapıldı**

- `LastOne.Api`: `POST /api/runs` (doğrulama, aynı anda tek koşu, hız sınırı), `GET /api/runs/{id}` (kaydı indir),
  `GET /api/runs/current`, `GET /api/runs/compare` (beş katman yan yana), `GET /api/stats`, SignalR hub'ı
  `/hubs/runs`.
- `Pacer`: kaydı seçilen hızda parçalara böler, sessiz aralıkları atlar ve duyurur.
- Kayıt biçimi belgelendi (`docs/kayit-semasi.md`) ve JSON Schema'sı yazıldı; bir test, kodda tanımlı her olay türünün
  belgede ve şemada olduğunu denetliyor. ADR 0007.

**Ölçülenler**

- 60 test (47 çekirdek, 2 kayıt biçimi, 11 API), 1,9 sn. API testi gerçek bir SignalR istemcisiyle canlı akışı alıyor
  ve olayların `ScenarioRunner.Run` ile birebir aynı olduğunu doğruluyor.
- Bellek (Release, yerel): boşta 70,6 MB çalışma kümesi, 40 canlı koşudan sonra 91 MB, 20 karşılaştırmadan sonra
  97,8 MB; yönetilen yığın 2,4 → 6,3 MB.

**Yapay zekâ nerede hızlandırdı, nerede düzeltme gerekti**

- Hızlandırdı: uç noktalar, hub ve testler tek seferde yazıldı.
- Düzeltme gerekti: minimal API sorgu dizesindeki enum'u (`fault=brokerDown`) büyük-küçük harfe duyarlı bağlıyordu;
  test yakaladı, ayrıştırma elle yapıldı ve sayısal değerler (`fault=7`) de reddedildi.
