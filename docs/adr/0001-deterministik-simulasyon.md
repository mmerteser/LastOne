# 0001 · Simülasyon motoru deterministiktir

**Durum:** kabul edildi · 2026-12-12

## Bağlam

Lab'ın sözü şu: "aynı senaryo numarası ve aynı ayarlar, aynı olaylar". Gerçek thread'lerle yarışan servisler her
çalıştırmada başka bir sıralama üretir. O zaman bir simülasyonu kaydedip başka bir makinede aynen oynatmak, aşamaları adil
karşılaştırmak ve "aşama 4'te fazla satış sıfır" iddiasını testle kanıtlamak mümkün olmaz.

## Karar

- Simülasyon motoru (`LastOne.Simulation`) **sanal saatli bir ayrık olay simülasyonudur** (discrete-event simulation).
  `Scheduler` olayları (zaman, sıra numarası) sırasıyla tek thread'de çalıştırır. Duvar saati ve thread havuzu
  kullanılmaz.
- Eşzamanlılık gerçektir ama zamanlanmıştır: Merkez aynı anda 8 isteği işler; bir isteğin okuması ile yazması arasına
  veritabanı gecikmesi girer, başka istekler o arada yazabilir. Versiyon çakışmaları bu yüzden oluşur ve yeniden denenir.
- Rastgelelik kendi yazdığımız SplitMix64 üretecinden gelir (`SimRandom`); dizisi .NET sürümünden bağımsızdır. Senaryo
  numarası (seed) bu üretecin başlangıç değeridir. Her konunun ayrı, adlı bir rastgele sayı akışı vardır (`customers`,
  `broker`, `merkez`, ...). Böylece bir aşamayı açmak daha çok mesaj ve gecikme çekse de **müşteriler aynı anda, aynı
  pazaryerine gelir**; karşılaştırma adildir.
- Simülasyon gerçek servisin kullandığı kodu çağırır: `StockItem`, `OrderIntakeHandler`, `OutboxRelay`. Portların bellek
  içi gerçeklemeleri anında tamamlanır; `Sync.Run` bir port asenkron biterse simülasyonu durdurur, çünkü bu
  determinizmi bozardı.

## Sonuçlar

- Bir simülasyon milisaniyeler sürer; testler her iddiayı 40 farklı senaryoda dener (`LayerTests`).
- Gecikmeler varsayımdır, ölçüm değildir (`Timing`). Her kayıt kullandığı değerleri içinde taşır; README ve arayüz
  süreleri "sanal ms" diye verir.
- Gerçek altyapıdaki eşzamanlılık ayrıca entegrasyon testleriyle (PostgreSQL, RabbitMQ) sınanır.
