# 0006 · Emniyet stoğu iki talep biçiminde ölçülür

**Durum:** kabul edildi · 2026-12-12

## Bağlam

İş tarafının kolay çözümü pazaryerlerine stoğu olduğundan az göstermektir. 1,5 saniyelik ani talepte talep stoktan çok fazla
olduğu için pazaryerleri yarışı kendi aralarında kaybeder: emniyet stoğu fazla satışı azaltır ama satış kaçırmaz.
Satış kaçırması, talep zamana yayıldığında ve anlık stok bildirimleri işlediğinde görünür. Tek bir yük biçimiyle ölçmek iddianın yarısını
saklardı.

## Karar

- Ana düğme ("100 eşzamanlı sipariş") hep 1,5 sn'lik ani yüktür; emniyet stoğu anahtarı bu yükte açılıp kapanır.
- Kaydedici ayrıca emniyet stoğunu 0, 1, 2 adetle; ani (1,5 sn) ve zamana yayılmış (20 sn) talepte; aşama 0, 1 ve 4'te
  40 farklı senaryo üzerinden ölçer. Arayüz bu tabloyu ayrı bir bölümde gösterir.

## Sonuçlar

- İki cümlelik özet ölçümden gelir: ani talepte fazla satışı azaltır ama bitirmez; zamana yayılmış talepte fazla satışı
  bitirir ama ürün stokta kalır; doğru mimaride (aşama 4) yalnız satış kaçırır.
