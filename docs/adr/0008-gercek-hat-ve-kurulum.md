# 0008 · Gerçek hat, tam kurulum ve CI

**Durum:** kabul edildi · 2026-12-12

## Bağlam

Simülasyon yöntemlerin ne yaptığını deterministik olarak gösterir; ama "bu kod gerçek veritabanında ve gerçek
mesaj kuyruğunda da çalışıyor mu" sorusunu yanıtlamaz. Bu ortamda Docker yok; CI'da var.

## Karar

- **Aynı kod, iki zemin.** `OrderIntakeHandler` ve `OutboxRelay` simülasyonda bellek-içi portlarla, gerçek hatta
  `EfMerkezStore` (SQLite ya da PostgreSQL) ve `InMemoryTransport` ya da `RabbitMqTransport` ile çalışır.
- **RabbitMQ:** tek kalıcı topic exchange; her pazaryerinin kalıcı kuyruğu kendi kararlarına (`verdict.carsi`) ve stok
  yayınlarına (`stock.all`) bağlı. Yayınlar kalıcıdır ve aracı onayı beklenir (publisher confirms): "yayınlandı",
  aracının mesajı aldığı demektir. Yayın ve tüketim ayrı bağlantılardadır; yayın hatası tüketicileri durdurmaz.
  Tüketici, işleyici başarılı olunca onaylar; hata olursa mesaj yeniden kuyruğa döner.
- **Şema:** `EnsureCreated` ile kurulur; göç (migration) yok. Bu bir lab; şema tek bir aggregate ve iki tablodur.
- **Outbox aktarıcısı** tek örnek varsayar (`ORDER BY id`). Birden çok örnekte `FOR UPDATE SKIP LOCKED` ile satır
  kilitlemek gerekir; bilinçli olarak yazılmadı.
- **`POST /api/real/burst`**: 100 rezervasyonu gerçek iş parçacıklarıyla aynı anda gönderir, outbox'ın boşalmasını ve
  pazaryerlerinin bildirimleri almasını bekler, sonucu döner. Deterministik değildir; değişmemesi gereken (fazla satış
  sıfır, veritabanında stok kadar rezervasyon) entegrasyon testleriyle kanıtlanır.
- **Entegrasyon testleri** `LASTONE_PG` ve `LASTONE_RABBITMQ` ortam değişkenlerinden okur: yerelde apt ile kurulmuş
  servisler, CI'da servis konteynerleri. Ayarsızsa atlanır; `LASTONE_REQUIRE_INFRA=1` (CI) iken atlanmak yerine
  başarısız olur, böylece CI'da sessizce atlanamaz.
- **CI** yalnız PR'da ve `main`'de koşar (gizli repo, ortak kota): .NET derleme ve testler (PostgreSQL ve RabbitMQ
  servis konteynerleriyle), kayıtların yeniden üretilip birebir aynı çıktığının denetimi, arayüz birim testleri, statik
  derlemenin `/lab/lastone/` altında Playwright E2E'si ve `docker compose` duman testi.

## Sonuçlar

- Yerel ölçüm (PostgreSQL 16, RabbitMQ 3.12, 4 çekirdek): aşama 4'te 100 eşzamanlı istek 1,0 sn'de bitti, 278 versiyon
  çakışması yeniden denendi, fazla satış 0, veritabanında 5 rezervasyon. Her mesaj iki kez gönderilince 200 istek,
  100 atlanan mükerrer mesaj, 426 çakışma, yine 0 fazla satış.
- Docker bu ortamda olmadığı için `docker-compose.yml` ve `Dockerfile` yalnız CI'da sınanır.
