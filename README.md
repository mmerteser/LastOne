# LastOne

**Yayında:** [mmerteser.github.io/LastOne](https://mmerteser.github.io/LastOne/) (tekrar oynatma modu, sunucusuz).
Canlı mod (sunucuda hesaplanan simülasyonlar, PostgreSQL ve RabbitMQ) için `docker compose up --build`.

> **In English.** LastOne is a .NET lab that shows how overselling happens when one product is sold on three
> marketplaces while its stock lives in a central ERP, and which patterns end it: stock events, central reservation
> with optimistic concurrency, a transactional outbox and an idempotent (inbox) consumer. A deterministic simulation
> replays 100 simultaneous orders under injected faults (broker outage, duplicates, delay, crash) and measures
> oversell, cancelled orders, missed sales and latency for every layer. The same intake and outbox code also runs on
> PostgreSQL and RabbitMQ; the interface is Angular, and the first release is a fully static replay of recorded runs.

Aynı ürün üç pazaryerinde satılıyor; stok Merkez'de, yani ERP'de tutuluyor: **5 adet**. 100 müşteri aynı anda
sipariş verince kaç kişiye "satıldı" denir? LastOne bunu canlı gösterir: mesajların servisler arasında nasıl aktığını,
fazla satışın oluştuğu anı ve yöntemler sırayla devreye girdikçe sayının nasıl sıfıra indiğini. Her yöntemin neyi
çözdüğünü **ve neyi çözmediğini** de ölçer.

Pazaryerleri (**Çarşı, Bedesten, Pasaj**) ve ERP (**Merkez**) hayalidir.

![Mesaj kuyruğu dururken aşama 2: Merkez 5 adedi rezerve etti, pazaryerlerine hiç onay ulaşmadı, 20 bildirim kayboldu](docs/img/canli-akis-koyu.png)

*Mesaj kuyruğu dururken aşama 2, simülasyonun ortasında: Merkez 5 adedi rezerve etmiş, pazaryerlerine tek onay
ulaşmamış, 20 bildirim kaybolmuş. Çift yazma (dual write) sorunu tam olarak bu: kayıt yazıldı, bildirim gitmedi.*

## Sorun

Pazaryerleri satıcının stoğunu kendi tarafında bir sayı olarak tutar ve o sayıya bakarak satar. Satıcının ERP'si ise
siparişi sonradan öğrenir. Arada geçen her milisaniye, aynı son ürünün iki kez satılabileceği bir aralıktır. Kampanya
anında bu aralıkta onlarca müşteri sipariş verir: biri ürünü alır, diğerlerinin siparişi iptal edilir, satıcı puan
kaybeder.

Bu lab, sorunu pazaryeri–ERP entegrasyonlarında yaşandığı haliyle kurar ve beş aşamada çözer. Her aşama bir öncekinin
üstüne bir yöntem ekler.

## Aşamalar

| Aşama | Ne yapar | Neyi çözer | Neyi çözmez |
| --- | --- | --- | --- |
| **0 · Aralıklı stok eşitleme** | Pazaryerleri stoğu 5 sn'de bir sorgular, aradaki satışları kendi sayacından yapar, siparişi sonra Merkez'e bildirir. | — | Hiçbir şeyi: ani talepte 15 müşteriye "satıldı" denir, stokta 5 adet vardır. |
| **1 · Anlık stok bildirimi** | Stok değişince Merkez pazaryerlerine anında bildirim gönderir; pazaryerleri sayacı milisaniyeler içinde düzeltir. | Aralığı daraltır. | Ani talep: bildirim yoldayken satış sürer; geç gelen eski stok bilgisi satışı yeniden açar. |
| **2 · Satıştan önce rezervasyon** | Pazaryeri siparişi onaylamadan önce Merkez'de stok ayırtır; aynı stok satırına aynı anda yazmayı versiyon kontrolü (iyimser kilitleme, optimistic locking) engeller. | Fazla satışı bitirir. | Çift yazma: rezervasyon kaydedilir, bildirim ayrı bir adımda gönderilir ve kaybolabilir. |
| **3 · Outbox** | Kayıt ve bildirim aynı veritabanı işleminde yazılır (transactional outbox); ayrı bir süreç bildirimi mesaj kuyruğu hazır olunca gönderir. | Kaybolan bildirimi bitirir. | En az bir kez teslim: aynı mesaj iki kez gelirse aynı sipariş için stok iki kez düşebilir. |
| **4 · Mükerrer mesaj kontrolü (inbox)** | Merkez işlediği her mesajın kimliğini aynı işlemde kaydeder; aynı mesaj ikinci kez gelirse atlar (idempotent tüketici). | Mükerrer stok düşümünü bitirir. | Hızı: outbox bildirimi güvenilir yapar, hızlı değil (mesaj kuyruğu kesintisinde en kötü gecikme 8,2 sn). |

Ayrıca iş tarafının kolay çözümü, **emniyet stoğu** (pazaryerlerine stoğu olduğundan az göstermek), aynı ölçülerle
karşılaştırılır.

**Arızalar:** mesaj kuyruğu 8 sn durur · siparişlerin ve bildirimlerin %35'i iki kez gelir · ağdaki her adım
0,8–2,5 sn yavaşlar · Merkez kaydettikten hemen sonra, yanıt vermeden çöker.

## Ölçülmüş karşılaştırma

Her hücre **fazla satış / iptal edilen sipariş / kaçan satış**; 40 farklı senaryonun ortalaması. Senaryo numarası
(seed) müşterilerin geliş anlarını ve gecikmeleri belirler; aynı numara her seferinde aynı sonucu verir. Aynı
müşteriler, aynı arıza; yalnız aşama değişir. Tanımlar [ADR 0005](docs/adr/0005-olculer.md)'te; tablo kaydedicinin
çıktısıdır (`dotnet run --project tools/LastOne.Recorder -- table`).

| Aşama | Arıza yok | Mesaj kuyruğu durur | Mesajlar mükerrer gelir | Ağ yavaşlar | Merkez çöker |
| --- | :---: | :---: | :---: | :---: | :---: |
| 0 Aralıklı stok eşitleme | 10 / 10 / 0 | 10 / 0 / 0 | 10 / 11,5 / 1,5 | 10 / 10,3 / 0,3 | 10,1 / 11,1 / 1 |
| 1 Anlık stok bildirimi | 4,9 / 4,9 / 0 | 10,3 / 0 / 0 | 3,7 / 5,2 / 1,5 | 10 / 10,4 / 0,4 | 15,8 / 16,8 / 1 |
| 2 Satıştan önce rezervasyon | 0 / 0 / 0 | 0 / 14,5 / 4,2 | 0 / 0 / 0,9 | 0 / 0 / 0 | 0 / 0 / 1 |
| 3 Outbox | 0 / 0 / 0 | 0 / 0 / 0 | 0 / 0 / 1,2 | 0 / 0 / 0 | 0 / 0 / 0 |
| 4 Mükerrer mesaj kontrolü (inbox) | 0 / 0 / 0 | 0 / 0 / 0 | 0 / 0 / 0 | 0 / 0 / 0 | 0 / 0 / 0 |

Okurken:

- **Mesaj kuyruğu dururken aşama 0 ve 1'de iptal sıfır** görünür, çünkü Merkez'in "karşılayamıyorum" kararları da
  kaybolur: fazla satış fark edilmez, müşteri bekler. Arayüz bunları "Merkez'den yanıt gelmedi" diye ayrıca sayar.
- **Merkez çökünce aşama 1, aşama 0'dan kötüdür:** yeniden açılan Merkez'in geç gönderdiği eski stok bilgisi,
  pazaryerlerinin kendi sayaçlarında düştüğü satışları siler ve satışı yeniden açar.
- **Gecikme (sanal süre).** Arızasız: aşama 0–2'de ortalama 69–72 ms, aşama 3–4'te 161 ms (outbox 200 ms'de bir
  taranır). Mesaj kuyruğu dururken aşama 2'de en kötü gecikme 30 sn (karar hiç gelmez, pazaryeri beklemeyi bırakır),
  aşama 3–4'te 8,2 sn (karar kesinti bitince gelir). Gecikmeler varsayımdır, ölçüm değildir; değerleri her kaydın
  içinde durur.

Testler bu iddiaları tek bir şanslı simülasyona bırakmaz: her biri 40 farklı senaryoda denenir
(`tests/LastOne.Tests/Simulation`).

### Emniyet stoğu

40 farklı senaryonun ortalaması; ani talepte 100 müşteri 1,5 sn içinde, zamana yayılmış talepte 20 sn içinde gelir.

| Talep · aşama | 0 adet az | 1 adet az | 2 adet az |
| --- | :---: | :---: | :---: |
| Ani · 0 (fazla satış / kaçan satış) | 10 / 0 | 7 / 0 | 4 / 0 |
| Ani · 1 | 4,9 / 0 | 3,4 / 0 | 1,8 / 0,2 |
| Zamana yayılmış · 1 | 0,3 / 0 | 0 / 0,7 | 0 / 1,8 |
| Zamana yayılmış · 4 | 0 / 0 | 0 / 0,4 | 0 / 1,4 |

Ani talepte fazla satışı azaltır ama bitirmez. Zamana yayılmış talepte fazla satışı bitirir ama ürün stokta kalır.
Rezervasyon, outbox ve inbox varken yalnız satış kaçırır ([ADR 0006](docs/adr/0006-emniyet-stogu.md)).

### Gerçek altyapıda

Simülasyon değil: 100 rezervasyon isteği gerçekten aynı anda, paralel olarak PostgreSQL 16 ve RabbitMQ 3.12'ye gider
(`POST /api/real/burst`, yerel makine, 4 çekirdek). Hangi isteğin önce kaydedileceğini zamanlama belirler; sayılar her
denemede değişir.

| Deneme | İstek | Süre | Yeniden denenen versiyon çakışması | Atlanan mükerrer mesaj | Fazla satış | Rezerve |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Aşama 4 | 100 | 1.027 ms | 278 | 0 | 0 | 5 |
| Aşama 4, her mesaj iki kez | 200 | 973 ms | 426 | 100 | 0 | 5 |

## Ekran

| İlk ekran (açık tema) | Telefon (koyu tema) | Telefonda karşılaştırma |
| --- | --- | --- |
| ![İlk ekran: hazır simülasyon, 10 fazla satış](docs/img/ilk-ekran-acik.png) | ![Telefon görünümü](docs/img/telefon-koyu.png) | ![Telefonda aşamaların karşılaştırması: her satır etiketli bir blok](docs/img/telefon-karsilastirma-koyu.png) |

![Aşamaları karşılaştır tablosu](docs/img/karsilastirma-acik.png)

Ekran görüntüleri Playwright ile statik derlemeden alındı. Sayfa açılır açılmaz hazır bir simülasyonun sonucunu
(aşama 0, arıza yok) gösterir; düğmeye basınca simülasyon baştan oynatılır.

## Mimari

```mermaid
flowchart LR
    subgraph P[Pazaryerleri]
        C[Çarşı]
        B[Bedesten]
        S[Pasaj]
    end
    subgraph M[Merkez]
        H["OrderIntakeHandler<br/>1 inbox kontrolü, stoğu oku, karar ver<br/>2 tek işlem: stok + outbox + inbox<br/>3 outbox yoksa bildirimi hemen gönder"]
        DB[("stock_items · outbox_messages · inbox_messages<br/>bellek içi / SQLite / PostgreSQL")]
        R[OutboxRelay]
    end
    T{{"Mesaj kuyruğu<br/>bellek içi / RabbitMQ"}}
    C & B & S -- "webhook, en az bir kez<br/>rezerve et / satışı kaydet" --> H
    H <--> DB
    R -- bekleyenleri oku --> DB
    R -- gönder --> T
    H -. "aşama 2: hemen gönder<br/>(çift yazma)" .-> T
    T -- "karar: verdict.{pazaryeri}<br/>stok: stock.all" --> C & B & S
    C & B & S -. "aşama 0: 5 sn'de bir stok sorgula" .-> DB
```

Aynı `OrderIntakeHandler` ve `OutboxRelay` iki zeminde çalışır:

```mermaid
flowchart TB
    D[LastOne.Domain<br/>StockItem, alan olayları, SafetyStock]
    A[LastOne.Application<br/>OrderIntakeHandler, OutboxRelay, portlar,<br/>InMemoryMerkezStore, InMemoryTransport]
    S[LastOne.Simulation<br/>sanal saat, senaryo numarası, pazaryerleri,<br/>Merkez, mesaj kuyruğu, arızalar, kayıt]
    I[LastOne.Infrastructure<br/>EfMerkezStore SQLite/PostgreSQL,<br/>RabbitMqTransport]
    API[LastOne.Api<br/>simülasyon başlatma, SignalR, karşılaştırma,<br/>gerçek altyapı ve webhook]
    W[web: Angular<br/>tekrar oynatma ve canlı mod]
    REC[tools/LastOne.Recorder<br/>50 kayıt ve ölçüm tabloları]
    D --> A --> S
    A --> I
    S --> API
    I --> API
    S --> REC --> W
    API -- SignalR --> W
```

- **Deterministik simülasyon:** sanal saatle çalışan bir ayrık olay simülasyonu (discrete-event simulation). Senaryo
  numarasından her konu için ayrı bir rastgele sayı akışı türetilir; böylece aşama değişse de müşteriler aynı anda
  gelir. Aynı senaryo numarası ve ayarlar bayt bayt aynı kaydı üretir; CI bunu her PR'da 50 kaydı yeniden üretip
  karşılaştırarak kontrol eder ([ADR 0001](docs/adr/0001-deterministik-simulasyon.md)).
- **Outbox ve inbox elle yazıldı**, hazır kütüphane yok ([ADR 0003](docs/adr/0003-outbox-inbox-elle.md)). Inbox'ın
  asıl koruması kayıt anındaki birincil anahtardır: aynı anda işlenen iki kopya ön kontrolü birlikte geçebilir.
- **Kayıt biçimi** belgelidir ve JSON Schema'sı vardır: [docs/kayit-semasi.md](docs/kayit-semasi.md).

## Nasıl çalıştırılır

Gerekenler: .NET 10 SDK, Node.js 22.

**Tekrar oynatma (statik, sunucusuz).** İlk yayın budur; bir alt yolda da çalışır.

```bash
cd web
npm ci
npx ng build --base-href /lab/lastone/   # çıktı: web/dist/web/browser
```

`dist/web/browser` klasörü herhangi bir statik sunucuya kopyalanır. GitHub Pages yayını `main`'e her push'ta
`.github/workflows/pages.yml` ile `/LastOne/` alt yolunda yapılır. Kayıtlar `public/runs/` içindedir; yeniden
üretmek için: `dotnet run --project tools/LastOne.Recorder -- record`.

**Canlı, tam kurulum (PostgreSQL ve RabbitMQ):**

```bash
docker compose up --build    # http://localhost:8080
```

`docker-compose.yml`, CI ve testlerdeki kullanıcı adı ve şifreler (`lastone/lastone`, `guest/guest`) yalnız yerel
geliştirme içindir; başka bir yerde kullanılmamalı.

**Canlı, hafif kurulum (Docker'sız; SQLite ve bellek içi kuyruk, tek süreç):**

```bash
(cd web && npm ci && npx ng build)
cp -r web/dist/web/browser src/LastOne.Api/wwwroot
echo '{ "mode": "live" }' > src/LastOne.Api/wwwroot/config.json
dotnet run --project src/LastOne.Api    # adres konsolda yazar
```

Canlı modda aynı anda tek simülasyon oynatılır; istemci adresi başına dakikada 12 başlatma sınırı vardır
([ADR 0007](docs/adr/0007-canli-mod.md)).

**Testler:**

```bash
dotnet test                                   # birim ve API testleri; PostgreSQL ve RabbitMQ yoksa entegrasyon testleri atlanır
LASTONE_PG="Host=localhost;Username=postgres;Password=...;Database=lastone" \
LASTONE_RABBITMQ="amqp://guest:guest@localhost:5672/" dotnet test   # entegrasyon testleriyle birlikte
cd web && npx ng test --watch=false && npm run build:sub && npx playwright test
```

## Nasıl yapıldı

LastOne, bir yapay zekâ kodlama ajanıyla (Claude Code) tek oturumda, kilometre taşı kilometre taşı yazıldı. Her
adımın ölçümleri ve ajanın nerede hızlandırıp nerede düzeltme gerektirdiği [docs/gunluk.md](docs/gunluk.md)'de.
Özet:

| Kilometre taşı | Ölçülen |
| --- | --- |
| Çekirdek | 47 test, 1,7 sn; 50 kayıt toplam 804 KiB; kaydedici bütün tabloları (2.770 simülasyon) 3,7 sn'de üretiyor, derleme kontrolü dahil |
| Canlı API | Canlı akış, `ScenarioRunner` çıktısıyla olay olay aynı (testle); bellek boşta 70,6 MB, 40 simülasyondan sonra 91 MB |
| Arayüz | İlk yük 53,9 kB sıkıştırılmış; statik derleme yazı tipleri ve 50 kayıtla 1,5 MB; 18 Playwright testi, 6 birim testi |
| Tam kurulum | 80 .NET testi PostgreSQL 16 ve RabbitMQ 3.12 ile yeşil (12,8 sn); gerçek 100 eşzamanlı istek 1,0 sn, fazla satış 0 |

Ajanın düzeltme gerektirdiği yerlerden örnekler: ilk modelde satıcının "karşılayamıyorum" kararı daha önce kaydedilmiş
bir siparişte yok sayılıyordu ve mükerrer mesajın zararı görünmüyordu; "kaçan satış"ın ilk tanımı, reddedilen
siparişe ayrılmış ürünü satılmış sayıyordu; telefonda sayfa 833 px'e taşıyordu; 100 paralel istek PostgreSQL'in
bağlantı sınırını aştı. Hepsini bir test ya da ölçüm yakaladı. Arayüzün ilk Türkçesi de fazla çeviri kokuyordu
("kalıp", "katman", "taşıyıcı", "tohum"); sektörde kullanılan karşılıklarla yeniden yazıldı.

## Lisans

MIT. Ayrıntı: [LICENSE](LICENSE).

## Kararlar

[docs/adr/](docs/adr/README.md): deterministik simülasyon, mimari (webhook ve mesaj kuyruğu), outbox ve inbox (ve
paket lisansları), depolama, ölçülerin tanımı, emniyet stoğu ölçümü, canlı mod, gerçek altyapı ve CI.
