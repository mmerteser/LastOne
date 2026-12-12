# 0002 · Siparişler webhook ile, bildirimler mesaj kuyruğu ile

**Durum:** kabul edildi · 2026-12-12

## Bağlam

Pazaryeri–ERP entegrasyonlarında iki yön farklı çalışır: pazaryeri siparişi satıcıya HTTP ile bildirir (webhook ya da
satıcının çektiği API); satıcı da stok değişikliğini kendi mesaj altyapısıyla pazaryerlerine iletir. "Mesaj kuyruğu
durur" arızasının çift yazma (dual write) sorununu göstermesi için Merkez'in, mesaj kuyruğu kapalıyken de çalışmaya
devam etmesi gerekir.

## Karar

- **Pazaryeri → Merkez: webhook.** En az bir kez teslim edilir: yanıt gecikirse (3 sn) ya da hata dönerse pazaryeri aynı
  mesaj kimliğiyle yeniden gönderir. "Mesajlar mükerrer gelir" arızası bazı webhook'ları iki kez yollar.
- Merkez isteği işler (inbox kontrolü, stok, outbox tek işlemde), sonra 202 döner. Kararını (rezerve edildi, stok yok,
  satış kaydedildi, karşılanamıyor) **mesaj kuyruğu üzerinden bildirim (event) olarak** gönderir; stok değişince
  (aşama 1+) bütün pazaryerlerine `StockChanged` bildirimi yayar.
- **Mesaj kuyruğu:** kuyruklar kalıcıdır; kapalıyken yeni mesaj kabul etmez, elindekileri açılınca teslim eder.
  Teslim en az bir kezdir.
- Pazaryeri tarafındaki tüketiciler zaten idempotenttir (aynı mesajı iki kez işlemek sonucu değiştirmez): stok
  bildirimleri mutlak değer ve versiyon taşır, eski versiyon yok sayılır; sipariş durumu bir kez kesinleşir. Inbox bu
  yüzden Merkez'in sipariş girişindedir: mükerrer mesajın stoğu iki kez düşürebildiği tek yer orasıdır.
- Aşama 0 ve 1'de pazaryeri siparişi kendi sayacına bakarak hemen onaylar; Merkez sonra "kaydettim" ya da "karşılayamıyorum"
  der. Aşama 2+'da pazaryeri önce rezervasyon ister, onayı Merkez'in kararı gelince verir.

## Sonuçlar

- Mesaj kuyruğu kapalıyken aşama 2 rezervasyonu kaydeder ama bildirimi kaybeder: sipariş bekler, 30 sn sonra pazaryeri
  iptal eder, rezerve edilen ürün stokta kalır. Aşama 3 aynı bildirimi mesaj kuyruğu açılınca gönderir.
- Merkez kaydettikten sonra, yanıt vermeden önce çöker; pazaryeri yeniden dener ve inbox'ın değeri görünür.
