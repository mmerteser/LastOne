# 0005 · Ölçülerin tanımı

**Durum:** kabul edildi · 2026-12-12

Bir sayının ne demek olduğu belli değilse karşılaştırma tablosu bir şey kanıtlamaz. Tanımlar `ScenarioRunner.Measure`
içindedir; burada düz Türkçesi var. Süreler sanal milisaniyedir.

| Ölçü | Tanım |
| --- | --- |
| **Fazla satış** | Müşteriye "satıldı" denen sipariş sayısının, stoktaki adedi aşan kısmı: `max(0, onaylanan − başlangıç stoğu)`. Sonradan iptal edilse de sayılır; müşteriye söz verilmiştir. Hiçbir servisin kendi inancına dayanmaz. |
| **İptal edilen sipariş** | Alınmış (onaylanmış ya da bekleyen) ve sonra iptal edilmiş sipariş. Müşteri etkisi budur. |
| **Kaçan satış** | Talep varken stokta kalan ürün: başlangıç stoğundan, Merkez'in stok ayırdığı **ve sonunda onaylı kalan** farklı sipariş sayısı çıkarılır. Aynı sipariş için iki kez ayrılan ürün, iptal edilen siparişe ayrılmış ürün ve emniyet stoğunun sakladığı ürün buraya düşer. |
| **Gecikme** | Siparişin alınmasından Merkez'in kararının pazaryerine ulaşmasına kadar geçen süre. Karar hiç gelmezse pazaryerinin beklediği süre (30 sn) sayılır. Ortalama ve en kötü değer verilir. Stoğu 0 görüp vazgeçen müşteri bu ölçüye girmez. |
| Reddedilen | Aşama 2+: müşteriye "satıldı" denmeden önce "stok yok" denen sipariş. İptal değildir. |
| Yanıtsız | Aşama 0–1: onaylanmış ama Merkez'den hiç yanıt gelmemiş sipariş. Fazla satış sessiz kalmış olabilir. |
| Kaybolan bildirim | Merkez'in kaydettiği ama mesaj kuyruğuna gönderemediği bildirim (çift yazma sorunu). |
| Mükerrer stok düşümü | Aynı sipariş için ikinci kez ayrılan ürün (mükerrer mesajın zararı). |
