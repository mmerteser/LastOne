# 0001 · Senaryo koşucusu deterministik bir simülasyondur

**Durum:** kabul edildi · 2026-12-12

## Bağlam

Lab'ın vaadi "aynı tohum ve senaryo, aynı olay dizisi". Gerçek iş parçacıklarıyla yarışan servisler her koşuda başka bir
sıralama üretir; bir koşuyu kaydedip başka bir makinede aynen oynatmak, katmanları adil karşılaştırmak ve "katman 4'te
fazla satış sıfır" iddiasını testle kanıtlamak bu yüzden mümkün olmaz.

## Karar

- Senaryo koşucusu (`LastOne.Simulation`) **sanal saatli bir ayrık olay simülasyonudur**. `Scheduler` olayları
  (zaman, sıra numarası) önceliğiyle tek iş parçacığında çalıştırır. Duvar saati ve iş parçacığı havuzu kullanılmaz.
- Eşzamanlılık gerçektir ama zamanlanmıştır: Merkez aynı anda 8 isteği işler; bir isteğin okuması ile yazması arasına
  veritabanı gecikmesi girer, başka istekler o arada yazabilir. Sürüm çakışmaları bu yüzden oluşur ve yeniden denenir.
- Rastgelelik kendi yazdığımız SplitMix64 üretecinden gelir (`SimRandom`); dizisi .NET sürümünden bağımsızdır.
  Her ilgi alanının ayrı, adlı bir akışı vardır (`customers`, `broker`, `merkez`, ...). Böylece bir katmanı açmak
  daha çok mesaj ve gecikme çekse de **müşteriler aynı anda, aynı pazaryerine gelir**; karşılaştırma adildir.
- Simülasyon gerçek servisin kullandığı kodu çağırır: `StockItem`, `OrderIntakeHandler`, `OutboxRelay`. Portların
  bellek-içi gerçeklemeleri anında tamamlanır; `Sync.Run` bir port eşzamansız biterse koşuyu durdurur, çünkü bu
  determinizmi bozardı.

## Sonuçlar

- Bir koşu milisaniyeler sürer; testler her iddiayı 40 tohumda dener (`LayerTests`).
- Gecikmeler varsayımdır, ölçüm değildir (`Timing`). Her kayıt kullandığı değerleri içinde taşır; README ve arayüz
  süreleri "sanal ms" diye verir.
- Gerçek altyapıdaki eşzamanlılık ayrıca entegrasyon testleriyle (PostgreSQL, RabbitMQ) sınanır.
