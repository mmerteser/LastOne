# Geliştirme günlüğü

Her kilometre taşında: tarih, ne yapıldı, ölçülen rakamlar, yapay zekânın hızlandırdığı ve düzeltme gereken yerler.

## 2026-12-12 · orkestratör

- Repo açıldı: çalışma kuralları (`CLAUDE.md`), README taslağı.

## 2026-12-12 · Kilometre taşı 1: çekirdek

**Ne yapıldı**

- Alan modeli (`LastOne.Domain`): `StockItem` aggregate'i (eldeki, rezerve, versiyon), dört alan olayı, `SafetyStock`.
- Ortak uygulama kodu (`LastOne.Application`): sipariş girişi `OrderIntakeHandler` üç açık adıma bölündü
  (hazırla, yaz, doğrudan yayınla) ki simülasyon adımların arasına zaman koyabilsin; `OutboxRelay`; inbox denetimi;
  `InMemoryMerkezStore`.
- Simülasyon motoru (`LastOne.Simulation`): sanal saat, senaryo numarasından türeyen adlı rastgele akışlar, üç pazaryeri, Merkez (aynı anda 8
  istek), mesaj kuyruğu; dört arıza (mesaj kuyruğu durur, mesajlar mükerrer gelir, ağ yavaşlar, Merkez çöker); emniyet stoğu.
- Kaydedici (`tools/LastOne.Recorder`): 50 kayıt (5 aşama × 5 arıza × emniyet stoğu açık/kapalı) ve 40 farklı senaryonun
  ortalamaları.
- ADR 0001–0006.

**Ölçülenler**

- 47 test, hepsi yeşil, 1,7 sn. Aşama iddiaları 40 senaryoda sınanıyor.
- 50 kayıt toplam 804 KiB (en büyüğü gzip ile 2,4 KiB'a iniyor), dizin 31 KiB; kaydedicinin bütün tabloları
  üretmesi 3,7 sn.
- Senaryo 42, arızasız: aşama 0'da 15 onay, 10 fazla satış; aşama 1'de 5; aşama 2–4'te 0. 40 farklı senaryonun ortalaması 10,0 /
  4,9 / 0 / 0 / 0.
- Mesaj kuyruğu 8 sn kapalıyken aşama 2: fazla satış 0 ama 16 iptal ve 4 kaçan satış (40 farklı senaryonun ortalaması 14,5 iptal,
  4,2 kaçan). Aşama 3 ve 4: sıfır iptal, sıfır kaçan, en kötü gecikme 8,2 sn (güvenilir, ama hızlı değil).
- Mesajlar mükerrer gelince aşama 3'te kaçan satış ortalaması 1,2, aşama 4'te 0.
- Merkez çökünce aşama 1, aşama 0'dan kötü (40 senaryoda 15,8'e karşı 10,1 fazla satış): Merkez toparlanırken yayınladığı
  geç stok bildirimleri pazaryerlerinin yerel düşümlerini siliyor ve satışı yeniden açıyor. Beklemediğim, ama gerçek bir
  davranış; arayüzde anlatılacak.

**Yapay zekâ nerede hızlandırdı, nerede düzeltme gerekti**

- Hızlandırdı: simülasyon iskeleti, testler ve kaydedici ilk denemede derlendi; 47 testin hepsi ilk çalıştırmada geçti.
- Düzeltme gerekti:
  - İlk modelde Merkez'in "karşılayamam" kararı, sipariş daha önce "kaydedildi" yanıtı aldıysa yok sayılıyordu; mükerrer
    mesajın zararı görünmüyordu. Satıcının iptali artık onaylı siparişi de iptal ediyor.
  - "Kaçan satış" ilk tanımda reddedilen siparişe ayrılmış ürünü satılmış sayıyordu; tanım "sonunda onaylı kalan"
    olarak düzeltildi (ADR 0005).
  - 1,5 sn'lik ani yükte emniyet stoğu hiç satış kaçırmıyordu: bu bir hata değil, ölçümün kendisi. İddianın öbür yarısı
    için zamana yayılmış talep ölçüsü eklendi (ADR 0006).
  - Mesaj kuyruğu kesintisi 150. ms'de başlayınca çoğu rezervasyon kesintiden önce bitiyordu; 60. ms'ye çekildi.
  - .NET 10 SDK'da xUnit v3 için `global.json`'da Microsoft.Testing.Platform seçmek gerekti.

## 2026-12-12 · Kilometre taşı 2: canlı API

**Ne yapıldı**

- `LastOne.Api`: `POST /api/runs` (doğrulama, aynı anda tek simülasyon, hız sınırı), `GET /api/runs/{id}` (kaydı indir),
  `GET /api/runs/current`, `GET /api/runs/compare` (beş aşama yan yana), `GET /api/stats`, SignalR hub'ı
  `/hubs/runs`.
- `Pacer`: kaydı seçilen hızda parçalara böler, sessiz aralıkları atlar ve duyurur.
- Kayıt biçimi belgelendi (`docs/kayit-semasi.md`) ve JSON Schema'sı yazıldı; bir test, kodda tanımlı her olay türünün
  belgede ve şemada olduğunu denetliyor. ADR 0007.

**Ölçülenler**

- 60 test (47 çekirdek, 2 kayıt biçimi, 11 API), 1,9 sn. API testi gerçek bir SignalR istemcisiyle canlı akışı alıyor
  ve olayların `ScenarioRunner.Run` ile birebir aynı olduğunu doğruluyor.
- Bellek (Release, yerel): boşta 70,6 MB çalışma kümesi, 40 canlı simülasyondan sonra 91 MB, 20 karşılaştırmadan sonra
  97,8 MB; yönetilen yığın 2,4 → 6,3 MB.

**Yapay zekâ nerede hızlandırdı, nerede düzeltme gerekti**

- Hızlandırdı: uç noktalar, hub ve testler tek seferde yazıldı.
- Düzeltme gerekti: minimal API sorgu dizesindeki enum'u (`fault=brokerDown`) büyük-küçük harfe duyarlı bağlıyordu;
  test yakaladı, ayrıştırma elle yapıldı ve sayısal değerler (`fault=7`) de reddedildi.

## 2026-12-12 · Kilometre taşı 3: arayüz

**Ne yapıldı**

- Angular 22 (bağımsız bileşenler, signals, zone'suz). Bütün metinler `src/app/i18n/texts.ts` içinde, tek bir
  `Texts` nesnesinde; İngilizce bir nesne daha eklemekle gelir.
- Servis düğümleri ve akan mesajlar (SVG; mesajlar Bézier eğrisi üzerinde `requestAnimationFrame` ile ilerliyor; dar
  ekranda dikey yerleşim), büyük "fazla satış" sayacı, iptal / kaçan satış / gecikme sayaçları, aşama anahtarları,
  arıza düğmeleri, emniyet stoğu anahtarı, olay günlüğü, aşama başına "ne oldu" açıklaması (simülasyonun kendi
  sayılarıyla), aşama karşılaştırma tablosu (40 farklı senaryonun ortalamasıyla), emniyet stoğu çalışması.
- Açılışta hazır simülasyon (aşama 0, arızasız) son haliyle görünüyor: ilk saniyede "10 fazla satış".
- Tekrar oynatma: kayıtlar `runs/` altından, base href'e göre göreli yükleniyor; canlı modda aynı arayüz SignalR'a
  bağlanıyor (SignalR istemcisi yalnız canlı modda indirilen ayrı bir parça).
- Erişilebilirlik: tek `h1`, doğal radyo düğmeleri ve anahtar, görünür odak, içeriğe geç bağlantısı, düğüm durumları
  ekran okuyucu için ayrıca liste, simülasyon sonu `aria-live` ile duyuruluyor. `prefers-reduced-motion`'da akan noktalar
  yerine "Adım adım özet", `prefers-reduced-transparency`'de düz zemin. Uyarı rengi koyu temada `#FF8A7A` (8,4:1),
  açık temada `#B3261E` (6,2:1); uyarılar ayrıca metin ve ⚠ işaretiyle.
- Tema: ilk açılışta sistem tercihi, seçim `localStorage`'da; `index.html`'deki satır içi betik temayı ilk boyamadan
  önce koyuyor.

**Ölçülenler**

- İlk yük 182,6 kB (sıkıştırılmış tahmini 52,9 kB); SignalR parçası 55,8 kB (12,8 kB), yalnız canlı modda.
  Statik derleme yazı tipleri ve 50 kayıtla birlikte toplam 1512 KiB.
- Playwright: 16 E2E testi (8 test senaryosu × masaüstü ve telefon), `/lab/lastone/` alt yolunda sunulan statik derlemeye
  karşı, 4,9 sn. Testler sayfadan başka bir adrese tek istek gitmediğini de denetliyor.
- Vitest: 6 birim testi (oynatıcı ve durum indirgeyici).
- Elle: masaüstü ve telefon boyutunda, açık ve koyu temada ekran görüntüsü alındı; canlı modda API'nin sunduğu arayüzle
  senaryo numarası 7, aşama 3, mesajlar mükerrer gelir simülasyonu sonuna kadar izlendi.

**Yapay zekâ nerede hızlandırdı, nerede düzeltme gerekti**

- Hızlandırdı: bileşenler, stiller ve testler ilk denemede derlendi; E2E testlerinin hepsi ilk çalıştırmada geçti.
- Düzeltme gerekti:
  - Telefonda sayfa 833 px genişliğe taşıyordu: Angular bileşen kabukları satır içi öğe olduğu için grid içinde
    daralamıyordu (`display: block; min-width: 0`).
  - Aşama düğmelerinin erişilebilir adı "2Satıştan önce rezervasyon" diye bitişikti; Playwright testi yazarken görüldü.
  - Dar yerleşimde Merkez kutusunun son satırı kesiliyordu.

## 2026-12-12 · Kilometre taşı 4: tam kurulum ve CI

**Ne yapıldı**

- `LastOne.Infrastructure`: `EfMerkezStore` (SQLite ve PostgreSQL; versiyon koşullu tek `UPDATE`, outbox ve inbox aynı
  işlemde), `RabbitMqTransport` (kalıcı topic exchange, publisher confirms, elle onay). `InMemoryTransport`
  uygulama katmanında.
- API'de gerçek hat: `POST /merkez/orders` (webhook), outbox aktarıcı arka plan servisi, `POST /api/real/burst`;
  arayüzde canlı modda "Gerçek altyapıda aynı yük" bölümü.
- Entegrasyon testleri: depo sözleşmesi (SQLite, PostgreSQL), 100 gerçek eşzamanlı rezervasyon, aynı anda gelen
  kopyalar, iki taşıma gerçeklemesinin (bellek içi ve RabbitMQ) yönlendirme ve yeniden teslim sözleşmesi, PostgreSQL outbox'ından RabbitMQ'ya uçtan uca
  (önce ulaşılamayan aracıyla).
- `Dockerfile`, `docker-compose.yml`, `.github/workflows/ci.yml`. ADR 0008.

**Ölçülenler**

- .NET testleri: 80 (çekirdek 49, API 15, entegrasyon 16), PostgreSQL 16 ve RabbitMQ 3.12 ile hepsi yeşil, 12,8 sn.
  Entegrasyon testleri art arda 3 kez çalıştırıldı, üçü de yeşil.
- Gerçek hat, PostgreSQL ve RabbitMQ (yerel, 4 çekirdek): 100 eşzamanlı rezervasyon 1.027 ms, 278 versiyon çakışması
  yeniden denendi, fazla satış 0, 5 rezervasyon, 115 bildirim teslim edildi. Her mesaj iki kez: 200 istek, 100 mükerrer
  mesaj atlandı, 426 çakışma, fazla satış 0. API'nin çalışma kümesi bu dört denemeden sonra 206 MB.
- Kaydedici iki ayrı derlemede (Debug ve Release) birebir aynı 50 kaydı üretti; CI bunu her PR'da denetliyor.

**Yapay zekâ nerede hızlandırdı, nerede düzeltme gerekti**

- Hızlandırdı: EF deposu, RabbitMQ bağlantısı ve entegrasyon testleri tek seferde derlendi.
- Düzeltme gerekti:
  - 100 paralel görev PostgreSQL'in bağlantı sınırını aştı ("too many clients"); havuz 30 bağlantıyla sınırlandı.
  - İlk RabbitMQ gerçeklemesi yayın ve tüketimde aynı bağlantıyı kullanıyordu; bir yayın hatası tüketicileri de kesecekti. Ayrıldı.
  - API test sunucuları aynı SQLite dosyasını paylaşıyordu; dosya adı örnek başına benzersiz yapıldı.
  - `RealBurst` hem tekil servis hem barındırılan servis olarak kayıtlı olduğu için iki kez dispose ediliyordu.

## 2026-12-12 · Kilometre taşı 5: README ve bitiş

**Ne yapıldı**

- Türkçe README (en üstte İngilizce özet): sorun, aşamalar (her biri neyi çözer, neyi çözmez), 40 farklı senaryoyla ölçülmüş
  karşılaştırma tablosu, emniyet stoğu tablosu, gerçek altyapı ölçümü, iki Mermaid diyagramı, Playwright ile alınmış
  dört ekran görüntüsü, çalıştırma yolları (statik, compose, Docker'sız canlı), "Nasıl yapıldı".
- Canlı moddaki gerçek altyapı bölümünde ayar kimlikleri ("sqlite", "memory") cümle içinde ham görünüyordu; görünen
  adlara çevrildi.

**Ölçülenler**

- CI'ın ilk çalıştırmasında üç iş de yeşil: .NET derleme, testler ve entegrasyon testleri (PostgreSQL ve RabbitMQ servis
  konteynerleri, kayıtların yeniden üretilip birebir aynı çıkması dahil) 87 sn; arayüz birim testleri ve E2E 51 sn;
  `docker compose` duman testi 83 sn.
- Compose duman testinde konteynerlerdeki PostgreSQL ve RabbitMQ'ya gerçek deneme: 200 istek (her mesaj iki kez),
  100 mükerrer mesaj atlandı, 527 versiyon çakışması yeniden denendi, fazla satış 0, 3.987 ms.
- Son durumda: 80 .NET testi, 6 Vitest, 16 Playwright testi; ilk yük 187,2 kB (sıkıştırılmış tahmini 53,9 kB).

**Yapay zekâ nerede hızlandırdı, nerede düzeltme gerekti**

- Hızlandırdı: `Dockerfile`, compose ve CI bu ortamda Docker olmadan yazıldı ve CI'da ilk denemede geçti.
- Düzeltme gerekti: README'deki ilk taslak tek senaryonun (42) sayılarını veriyordu; "mesajlar mükerrer gelir" altında aşama 3'ün
  kaçan satışı o senaryoda 0, 40 farklı senaryonun ortalamasında 1,2. Tablo, tek simülasyonun şansına bırakmamak için ortalamalarla
  verildi.

## 2026-12-12 · İnceleme sonrası: telefonda kart içi taşma

- Orkestratörün isteği: sayfa düzeyindeki `scrollWidth` denetimi, kartın içinde gizlenen taşmayı yakalamıyordu.
  Playwright'a öğe düzeyinde bir test eklendi: her kartın her görünür öğesi kartın sınırları içinde kalmalı ve
  kaydırma ya da kırpma kabı içinde gizli taşma olmamalı.
- Test ilk çalıştırmada gerçekten kırmızıydı: telefonda karşılaştırma tablosu 358 px'lik kartın içinde 795 px genişlikteydi
  (yatay kaydırmayla). Düzeltme: 640 px altında iki tablo da satır başına etiketli bir bloğa dönüşüyor; başlık satırı
  ekran okuyucular için görünmez olarak kalıyor. Seçili satırın vurgu çizgisi dar düzende rakamın üstüne biniyordu;
  o da düzeltildi.
- Playwright: 18 test (9 test senaryosu × masaüstü ve telefon), hepsi yeşil. Telefon ekran görüntüsü karşılaştırma tablosunu
  da gösterecek şekilde eklendi.

## 2026-12-12 · Türkçe metinlerin elden geçirilmesi

**Ne yapıldı**

- Mert'in geri bildirimi: "Kalıp ne demek? Doğrudan İngilizceden çevirdiysen bunu yapma." Arayüzün bütün metinleri
  (`web/src/app/i18n/texts.ts`), README'nin Türkçe kısmı, ADR'ler, kayıt biçimi belgesi ve bu günlük, bir e-ticaret
  yöneticisinin ve Türk yazılımcının gerçekten kullandığı Türkçeyle yeniden yazıldı. Hitap "sen".
- Sözlük: kalıp → yöntem; katman → aşama; taşıyıcı → mesaj kuyruğu; tohum → senaryo numarası; koşu → simülasyon;
  güvenlik stoğu → emniyet stoğu; çoğalan mesaj → mükerrer mesaj; olay (arayüzde) → bildirim; sürüm (satır sürümü) →
  versiyon; birim → adet; gösterilen stok → görünen stok; çekme → stok sorgulama. Aşama adları: Aralıklı stok
  eşitleme, Anlık stok bildirimi, Satıştan önce rezervasyon, Outbox, Mükerrer mesaj kontrolü (inbox).
- Yazılımcıların İngilizce kullandığı terimler (outbox, inbox, webhook) kaldı; ilk geçtikleri yerde ne oldukları
  sade Türkçeyle söyleniyor.
- Kendi seçimlerim ve gerekçeleri: "sürüm" yerine "versiyon", çünkü Türk yazılımcılar satır versiyonu için bunu
  kullanıyor, "sürüm" daha çok yazılım sürümü için; "kullanılabilir" yerine "satılabilir", çünkü e-ticarette stok
  böyle okunuyor; "Gecikme" arızası "Ağ yavaşlar" oldu, çünkü sayaçlardaki "gecikme" ölçüsüyle karışıyordu;
  "Sona atla" → "Sonuca geç".
- "Tekrar oynatma" bilerek değişmedi: önerilen "Kayıttan oynatma"yı Mert geri çevirdi, mod adı aynı kaldı.
- Mesaj kuyruğu düğümündeki "kaybolan bildirim" satırı uzadığı için masaüstünde kutu genişletildi, dar ekranda iki
  satıra bölündü. Ekran görüntüleri yenilendi; ADR 0006'nın dosya adı `0006-emniyet-stogu.md` oldu.

**Yapay zekâ nerede düzeltme gerektirdi**

- Belgelerde terimleri değiştirmek için yazdığım toplu değiştirme, kelimenin içinde geçen eşleşmeleri de değiştirdi:
  "koşul" "simülasyonl"e, "sürümleri" "versiyonlari"ye, "uygulama katmanı" (yazılım katmanı) "uygulama aşaması"na
  dönüştü. Değişen her dosya tek tek okunup elle düzeltildi; README baştan yazıldı.

## 2026-12-12 · Herkese açık repo ve GitHub Pages

- Mert'in kararı: repo herkese açılıyor, lisans MIT, statik arayüz GitHub Pages'ten yayınlanıyor
  (https://mmerteser.github.io/LastOne/).
- `LICENSE` (MIT), `.github/workflows/pages.yml` (`main`'e push ve elle tetikleme; Node 22, `npm ci`,
  `/LastOne/` alt yoluna derleme, `config.json`'ın tekrar oynatma modunda olduğunun kontrolü, `upload-pages-artifact`
  ve `deploy-pages`; aynı anda tek yayın). README'nin en üstünde yayın adresi ve canlı mod için `docker compose` notu.
- Compose, CI ve testlerdeki kullanıcı adı ve şifrelerin yalnız yerel geliştirme için olduğu README'de, compose
  dosyasında ve CI'da birer satırla belirtildi.
- Playwright'in hedef alt yolu artık `BASE_PATH` ile seçiliyor. `/LastOne/` alt yolunda 18 E2E testinin hepsi yerelde
  geçti; CI `/lab/lastone/` ile koşmaya devam ediyor.
