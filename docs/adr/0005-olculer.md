# 0005 · Ölçülerin tanımı

**Durum:** kabul edildi · 2026-12-12

Bir sayının ne demek olduğu belli değilse karşılaştırma tablosu bir şey kanıtlamaz. Tanımlar `ScenarioRunner.Measure`
içindedir; burada düz Türkçesi var. Süreler sanal milisaniyedir.

| Ölçü | Tanım |
| --- | --- |
| **Fazla satış** | Müşteriye "satıldı" denen sipariş sayısının, var olan birimi aşan kısmı: `max(0, onaylanan − başlangıç stoğu)`. Sonradan iptal edilse de sayılır; müşteriye söz verilmiştir. Hiçbir servisin kendi inancına dayanmaz. |
| **İptal edilen sipariş** | Alınmış (onaylanmış ya da bekleyen) ve sonra iptal edilmiş sipariş. Müşteri etkisi budur. |
| **Kaçan satış** | Talep varken rafta kalan birim: başlangıç stoğundan, Merkez'in birim ayırdığı **ve sonunda onaylı kalan** farklı sipariş sayısı çıkarılır. Aynı siparişe iki kez ayrılan birim, iptal edilen siparişe ayrılmış birim ve güvenlik stoğunun sakladığı birim buraya düşer. |
| **Gecikme** | Siparişin alınmasından Merkez'in kararının pazaryerine ulaşmasına kadar geçen süre. Karar hiç gelmezse pazaryerinin beklediği süre (30 sn) sayılır. Ortalama ve en kötü değer verilir. Kapıdan dönen müşteri bu ölçüye girmez. |
| Reddedilen | Katman 2+: müşteriye "satıldı" denmeden önce "stok yok" denen sipariş. İptal değildir. |
| Yanıtsız | Katman 0–1: onaylanmış ama Merkez'den hiç ses gelmemiş sipariş. Fazla satış sessiz kalmış olabilir. |
| Kayıp olay | Merkez'in yazdığı ama yayınlayamadığı olay (çift yazma sorunu). |
| Çift düşüm | Aynı sipariş için ikinci kez ayrılan birim. |
