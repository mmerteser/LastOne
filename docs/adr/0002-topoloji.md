# 0002 · Siparişler webhook ile, olaylar taşıyıcı ile

**Durum:** kabul edildi · 2026-12-12

## Bağlam

Pazaryeri–ERP entegrasyonlarında iki yön farklı yaşar: pazaryeri siparişi satıcıya HTTP ile bildirir (webhook ya da
satıcının çektiği API); satıcı da stok değişikliğini kendi olay hattından pazaryerlerine yayar. "Taşıyıcıyı durdur"
arızasının çift yazma sorununu göstermesi için Merkez'in, taşıyıcı kapalıyken de iş yapmaya devam etmesi gerekir.

## Karar

- **Pazaryeri → Merkez: webhook.** En az bir kez teslim edilir: yanıt gecikirse (3 sn) ya da hata dönerse pazaryeri
  aynı mesaj kimliğiyle yeniden gönderir. "Mesajı çoğalt" arızası bazı webhook'ları iki kez yollar.
- Merkez isteği işler (inbox denetimi, stok, outbox tek işlemde), sonra 202 döner. Kararı (rezerve edildi, reddedildi,
  satış kaydedildi, karşılanamaz) **taşıyıcı üzerinden olay olarak** gönderir; stok değişince (katman 1+) bütün
  pazaryerlerine `StockChanged` yayar.
- **Taşıyıcı:** kuyruklar kalıcıdır; kapalıyken yeni yayını reddeder, elindekini açılınca teslim eder. Teslim en az bir
  kezdir.
- Pazaryeri tarafındaki tüketiciler doğal olarak idempotenttir: stok olayları mutlak değer ve sürüm taşır, eski sürüm
  yok sayılır; sipariş durumu bir kez kesinleşir. Inbox bu yüzden Merkez'in sipariş girişindedir: tekrar eden mesajın
  stoğu iki kez düşürebildiği tek yer orasıdır.
- Katman 0 ve 1'de pazaryeri siparişi kendi sayacına bakarak hemen onaylar; Merkez sonra "kaydettim" ya da
  "karşılayamam" der. Katman 2+'da pazaryeri önce rezervasyon ister, onayı karar olayı gelince verir.

## Sonuçlar

- Taşıyıcı kapalıyken katman 2, rezervasyonu yazar ama olayı kaybeder: sipariş bekler, 30 sn sonra pazaryeri iptal eder,
  rezerve birim rafta kalır. Katman 3 aynı olayı taşıyıcı açılınca gönderir.
- Merkez'in çökmesi yazmadan sonra, yanıttan önce olur; pazaryeri yeniden dener ve inbox'ın değeri görünür.
