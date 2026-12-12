# LastOne

> **In English.** LastOne is a .NET lab that shows how overselling happens when one product is sold on three
> marketplaces while its stock lives in a central ERP, and which patterns end it: stock events, central reservation
> with optimistic concurrency, a transactional outbox and an idempotent (inbox) consumer. A deterministic simulation
> replays 100 simultaneous orders under injected faults (broker outage, duplicates, delay, crash) and measures
> oversell, cancelled orders, missed sales and latency for every layer. The same intake and outbox code also runs on
> PostgreSQL and RabbitMQ; the interface is Angular, and the first release is a fully static replay of recorded runs.

Aynı ürün üç pazaryerinde satılıyor; stok merkezde, ERP'de tutuluyor: **5 adet**. 100 müşteri aynı anda gelince kaç
kişiye "satıldı" denir? LastOne bu soruyu canlı gösterir: mesajların servisler arasında aktığını, fazla satışın
oluştuğu anı ve kalıplar tek tek açıldıkça sayının nasıl sıfıra indiğini. Her kalıbın neyi çözdüğünü **ve neyi
çözmediğini** de ölçer.

Pazaryerleri (**Çarşı, Bedesten, Pasaj**) ve ERP (**Merkez**) hayalidir.

![Taşıyıcı dururken katman 2: Merkez 5 birimi rezerve etti, pazaryerleri hiçbir onay almadı, 20 olay kayboldu](docs/img/canli-akis-koyu.png)

*Taşıyıcı dururken katman 2, koşunun ortasında: Merkez 5 birimi rezerve etmiş, pazaryerlerine tek onay ulaşmamış,
20 olay kaybolmuş. Çift yazma sorunu tam olarak bu.*

## Sorun

Pazaryerleri satıcının stoğunu kendi tarafında bir sayı olarak tutar ve o sayıya bakarak satar. Satıcının ERP'si ise
siparişi sonradan öğrenir. Arada geçen her milisaniye, aynı son ürünün iki kez satılabileceği bir penceredir. Kampanya
anında bu pencereden onlarca müşteri geçer: biri ürünü alır, diğerlerinin siparişi iptal edilir, satıcı puan kaybeder.

Bu lab, sorunu pazaryeri–ERP entegrasyonlarında yaşanmış haliyle kurar ve beş katmanda çözer.

## Katmanlar

| Katman | Ne yapar | Neyi çözer | Neyi çözmez |
| --- | --- | --- | --- |
| **0 · Saf senkron** | Pazaryerleri stoğu 5 sn'de bir çeker, kendi sayacından satar, siparişi sonra Merkez'e bildirir. | — | Her şeyi: ani yükte 15 müşteriye "satıldı" denir, 5 birim vardır. |
| **1 · Olayla stok yayını** | Merkez stok değişince olay yayınlar; pazaryerleri sayacı milisaniyeler içinde düzeltir. | Pencereyi daraltır. | Ani yük: olay yoldayken satış sürer; geç gelen eski stok satışı yeniden açar. |
| **2 · Merkezi rezervasyon** | Pazaryeri onaydan önce Merkez'de birim ayırtır; stok satırı sürümle korunur (iyimser eşzamanlılık). | Fazla satışı bitirir. | Çift yazma: rezervasyon yazılır, olay ayrı adımda yayınlanır ve kaybolabilir. |
| **3 · Transactional outbox** | Olay, rezervasyonla aynı işlemde yazılır; aktarıcı taşıyıcı hazır olunca gönderir. | Kayıp olayı bitirir. | En az bir kez teslim: tekrar gelen mesaj aynı siparişe ikinci birim ayırabilir. |
| **4 · Idempotent tüketici (inbox)** | Merkez işlediği mesaj kimliğini aynı işlemde saklar, tekrarı atlar. | Çift düşümü bitirir. | Hızı: outbox, olayı güvenilir yapar, hızlı değil (taşıyıcı kesintisinde en kötü gecikme 8,2 sn). |

Ayrıca iş tarafının kolay çözümü, **güvenlik stoğu** (pazaryerlerine stoğu eksik göstermek), aynı ölçülerle
karşılaştırılır.

**Arızalar:** taşıyıcı 8 sn durur · webhook'ların ve teslimlerin %35'i iki kez gelir · her ağ adımı 0,8–2,5 sn yavaşlar ·
Merkez yazdıktan hemen sonra, yanıt vermeden çöker.

## Ölçülmüş karşılaştırma

Her hücre **fazla satış / iptal edilen sipariş / kaçan satış**; 1..40 tohumlarının ortalaması. Aynı müşteriler, aynı
arıza; yalnız katman değişir. Tanımlar [ADR 0005](docs/adr/0005-olculer.md)'te, kaydedicinin çıktısıdır
(`dotnet run --project tools/LastOne.Recorder -- table`).

| Katman | Arıza yok | Taşıyıcı durur | Mesaj çoğalır | Gecikme | Tüketici çöker |
| --- | :---: | :---: | :---: | :---: | :---: |
| 0 Saf senkron | 10 / 10 / 0 | 10 / 0 / 0 | 10 / 11,5 / 1,5 | 10 / 10,3 / 0,3 | 10,1 / 11,1 / 1 |
| 1 Olayla stok yayını | 4,9 / 4,9 / 0 | 10,3 / 0 / 0 | 3,7 / 5,2 / 1,5 | 10 / 10,4 / 0,4 | 15,8 / 16,8 / 1 |
| 2 Merkezi rezervasyon | 0 / 0 / 0 | 0 / 14,5 / 4,2 | 0 / 0 / 0,9 | 0 / 0 / 0 | 0 / 0 / 1 |
| 3 Transactional outbox | 0 / 0 / 0 | 0 / 0 / 0 | 0 / 0 / 1,2 | 0 / 0 / 0 | 0 / 0 / 0 |
| 4 Idempotent tüketici | 0 / 0 / 0 | 0 / 0 / 0 | 0 / 0 / 0 | 0 / 0 / 0 | 0 / 0 / 0 |

Okurken:

- **Taşıyıcı dururken katman 0 ve 1'de iptal sıfır** görünür, çünkü Merkez'in "karşılayamam" kararları da kaybolur:
  fazla satış sessiz kalır, müşteri bekler. Arayüz bunları "yanıtsız" diye ayrıca sayar.
- **Merkez çökünce katman 1, katman 0'dan kötüdür:** toparlanan Merkez'in geç yayınladığı eski stok, pazaryerlerinin
  yerel düşümlerini siler ve satışı yeniden açar.
- **Gecikme (sanal süre).** Arızasız: katman 0–2'de ortalama 69–72 ms, katman 3–4'te 161 ms (outbox 200 ms'de bir
  taranır). Taşıyıcı dururken katman 2'de en kötü gecikme 30 sn (karar hiç gelmez, pazaryeri vazgeçer), katman 3–4'te
  8,2 sn (karar kesinti bitince gelir). Gecikmeler varsayımdır, ölçüm değildir; değerleri her kaydın içinde durur.

Testler bu iddiaları tek bir şanslı koşuya bırakmaz: her biri 40 tohumda denenir (`tests/LastOne.Tests/Simulation`).

### Güvenlik stoğu

40 tohum ortalaması; ani talep 100 müşteri 1,5 sn'de, yayılmış talep 20 sn'de.

| Talep · katman | 0 birim eksik | 1 birim eksik | 2 birim eksik |
| --- | :---: | :---: | :---: |
| Ani · 0 (fazla satış / kaçan) | 10 / 0 | 7 / 0 | 4 / 0 |
| Ani · 1 | 4,9 / 0 | 3,4 / 0 | 1,8 / 0,2 |
| Yayılmış · 1 | 0,3 / 0 | 0 / 0,7 | 0 / 1,8 |
| Yayılmış · 4 | 0 / 0 | 0 / 0,4 | 0 / 1,4 |

Ani yükte fazla satışı azaltır ama bitirmez. Yayılmış talepte fazla satışı bitirir ama birim rafta kalır. Rezervasyon,
outbox ve inbox varken yalnız satış kaçırır ([ADR 0006](docs/adr/0006-guvenlik-stogu.md)).

### Gerçek altyapıda

Simülasyon değil: 100 rezervasyon isteği aynı anda, gerçek iş parçacıklarıyla PostgreSQL 16 ve RabbitMQ 3.12'ye
(`POST /api/real/burst`, yerel makine, 4 çekirdek). Deterministik değildir; sayılar her koşuda değişir.

| Koşu | İstek | Süre | Yeniden denenen sürüm çakışması | Atlanan tekrar | Fazla satış | Rezerve |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Katman 4 | 100 | 1.027 ms | 278 | 0 | 0 | 5 |
| Katman 4, her mesaj iki kez | 200 | 973 ms | 426 | 100 | 0 | 5 |

## Ekran

| İlk ekran (açık tema) | Telefon (koyu tema) | Telefonda karşılaştırma |
| --- | --- | --- |
| ![İlk ekran: hazır koşu, 10 fazla satış](docs/img/ilk-ekran-acik.png) | ![Telefon görünümü](docs/img/telefon-koyu.png) | ![Telefonda katmanlar yan yana: her satır etiketli bir blok](docs/img/telefon-karsilastirma-koyu.png) |

![Katmanlar yan yana tablosu](docs/img/karsilastirma-acik.png)

Ekran görüntüleri Playwright ile statik derlemeden alındı. Sayfa açılır açılmaz hazır bir koşuyu (katman 0, arızasız)
son haliyle gösterir; düğmeye basınca koşu baştan oynar.

## Mimari

```mermaid
flowchart LR
    subgraph P[Pazaryerleri]
        C[Çarşı]
        B[Bedesten]
        S[Pasaj]
    end
    subgraph M[Merkez]
        H["OrderIntakeHandler<br/>1 inbox denetimi, stok yükle, karar ver<br/>2 tek işlem: stok + outbox + inbox<br/>3 outbox yoksa doğrudan yayın"]
        DB[("stock_items · outbox_messages · inbox_messages<br/>bellek-içi / SQLite / PostgreSQL")]
        R[OutboxRelay]
    end
    T{{"Taşıyıcı<br/>bellek-içi / RabbitMQ"}}
    C & B & S -- "webhook, en az bir kez<br/>rezerve et / satışı kaydet" --> H
    H <--> DB
    R -- bekleyenleri oku --> DB
    R -- yayınla --> T
    H -. "katman 2: doğrudan yayın<br/>(çift yazma)" .-> T
    T -- "karar: verdict.{pazaryeri}<br/>stok: stock.all" --> C & B & S
    C & B & S -. "katman 0: 5 sn'de bir çek" .-> DB
```

Aynı `OrderIntakeHandler` ve `OutboxRelay` iki zeminde çalışır:

```mermaid
flowchart TB
    D[LastOne.Domain<br/>StockItem, olaylar, SafetyStock]
    A[LastOne.Application<br/>OrderIntakeHandler, OutboxRelay, portlar,<br/>InMemoryMerkezStore, InMemoryTransport]
    S[LastOne.Simulation<br/>sanal saat, tohumlu akışlar, pazaryerleri,<br/>Merkez, taşıyıcı, arızalar, kayıt]
    I[LastOne.Infrastructure<br/>EfMerkezStore SQLite/PostgreSQL,<br/>RabbitMqTransport]
    API[LastOne.Api<br/>koşu başlatma, SignalR, karşılaştırma,<br/>gerçek hat ve webhook]
    W[web: Angular<br/>tekrar oynatma ve canlı mod]
    REC[tools/LastOne.Recorder<br/>50 kayıt ve ölçüm tabloları]
    D --> A --> S
    A --> I
    S --> API
    I --> API
    S --> REC --> W
    API -- SignalR --> W
```

- **Deterministik koşucu:** sanal saatli ayrık olay simülasyonu; her ilgi alanının kendi adlı, tohumlu rastgele akışı
  var, böylece katman değişse de müşteriler aynı anda gelir. Aynı tohum ve senaryo bayt bayt aynı kaydı üretir; CI
  bunu her PR'da 50 kaydı yeniden üretip karşılaştırarak denetler ([ADR 0001](docs/adr/0001-deterministik-simulasyon.md)).
- **Outbox ve inbox elle yazıldı**, kütüphane yok ([ADR 0003](docs/adr/0003-outbox-inbox-elle.md)). Inbox'ın asıl
  koruması yazma anındaki birincil anahtardır: aynı anda işlenen iki kopya okuma denetimini birlikte geçebilir.
- **Kayıt biçimi** belgelidir ve JSON Schema'sı vardır: [docs/kayit-semasi.md](docs/kayit-semasi.md).

## Nasıl çalıştırılır

Gerekenler: .NET 10 SDK, Node.js 22.

**Tekrar oynatma (statik, sunucusuz).** İlk yayın budur; bir alt yolda da çalışır.

```bash
cd web
npm ci
npx ng build --base-href /lab/lastone/   # çıktı: web/dist/web/browser
```

`dist/web/browser` klasörü herhangi bir statik sunucuya kopyalanır. Kayıtlar `public/runs/` içindedir;
yeniden üretmek için: `dotnet run --project tools/LastOne.Recorder -- record`.

**Canlı, tam kurulum (PostgreSQL ve RabbitMQ):**

```bash
docker compose up --build    # http://localhost:8080
```

**Canlı, hafif (Docker'sız; SQLite ve bellek-içi taşıyıcı, tek süreç):**

```bash
(cd web && npm ci && npx ng build)
cp -r web/dist/web/browser src/LastOne.Api/wwwroot
echo '{ "mode": "live" }' > src/LastOne.Api/wwwroot/config.json
dotnet run --project src/LastOne.Api    # adres konsolda yazar
```

Canlı modda aynı anda tek koşu oynar; istemci adresi başına dakikada 12 başlatma sınırı vardır
([ADR 0007](docs/adr/0007-canli-mod.md)).

**Testler:**

```bash
dotnet test                                   # birim, API; PostgreSQL ve RabbitMQ yoksa entegrasyon testleri atlanır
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
| Çekirdek | 47 test, 1,7 sn; 50 kayıt toplam 804 KiB; kaydedici bütün tabloları (2.770 koşu) 3,7 sn'de üretiyor, derleme denetimi dahil |
| Canlı API | Canlı akış, `ScenarioRunner` çıktısıyla olay olay aynı (testle); bellek boşta 70,6 MB, 40 koşudan sonra 91 MB |
| Arayüz | İlk yük 53,9 kB sıkıştırılmış; statik derleme yazı tipleri ve 50 kayıtla 1,5 MB; 18 Playwright testi, 6 birim testi |
| Tam kurulum | 80 .NET testi PostgreSQL 16 ve RabbitMQ 3.12 ile yeşil (12,8 sn); gerçek 100 eşzamanlı istek 1,0 sn, fazla satış 0 |

Ajanın düzeltme gerektirdiği yerlerden örnekler: ilk modelde satıcının "karşılayamam" kararı daha önce kaydedilmiş bir
siparişte yok sayılıyordu ve çoğalan mesajın zararı görünmüyordu; "kaçan satış" ilk tanımında reddedilen siparişe
ayrılmış birimi satılmış sayıyordu; telefonda sayfa 833 px'e taşıyordu; 100 paralel istek PostgreSQL'in bağlantı
sınırını aştı. Hepsi bir testin ya da ölçümün yakaladığı yerlerdir.

## Kararlar

[docs/adr/](docs/adr/README.md): deterministik simülasyon, topoloji, outbox ve inbox (ve paket lisansları), depolama,
ölçülerin tanımı, güvenlik stoğu ölçümü, canlı mod, gerçek hat ve CI.
