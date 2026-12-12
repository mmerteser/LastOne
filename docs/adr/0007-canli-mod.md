# 0007 · Canlı mod: önce hesapla, sonra ölçülü hızda oynat

**Durum:** kabul edildi · 2026-12-12

## Bağlam

Simülasyon motoru bir simülasyonu milisaniyeler içinde bitirir. İzleyen kişi ise mesajların akışını görmek ister. Canlı modun
herkese açık bir sunucuda da makul kaynakla çalışması gerekir.

## Karar

- `POST /api/runs` simülasyonu hemen hesaplar, sonra `Pacer` ile seçilen hızda (sanal ms / gerçek ms; varsayılan 0,25)
  SignalR üzerinden bütün istemcilere oynatır. Sonuç, aynı ayarlarla `ScenarioRunner.Run`'ın verdiğiyle birebir
  aynıdır; API testi bunu olay olay (event by event) karşılaştırır.
- 1,5 sn'den uzun sessiz aralıklar atlanır ve duyurulur (`skipped`). Mesaj kuyruğu kesintisinde 30 sn bekleyen siparişi
  izlemek gerekmez; atlamanın olduğu da gizlenmez.
- **Aynı anda tek simülasyon.** İkinci istek `409` alır. Simülasyon başlatma HTTP'dedir, hub yalnız iter: böylece hız sınırı
  (istemci adresi başına dakikada 12 başlatma, 60 okuma) ASP.NET Core'un kendi `RateLimiter`'ıyla uygulanır.
- Son 20 kayıt bellekte tutulur ve indirilebilir; karşılaştırma sonuçları girdilerine göre önbelleğe alınır (en çok 500).
- Kayıttan oynatma modundaki oynatıcı aynı hızlandırma ve atlama kurallarını TypeScript'te uygular.

## Sonuçlar

- Bellek (Release, yerel ölçüm): boşta 70,6 MB çalışma kümesi; 40 simülasyondan sonra 91 MB; 20 karşılaştırmadan sonra
  97,8 MB. Yönetilen yığın 2,4 MB'tan 6,3 MB'a çıkıyor. Simülasyon başına maliyet küçük, tutulan kayıt sayısı sınırlı.
