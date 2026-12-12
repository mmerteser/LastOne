# 0006 · Güvenlik stoğu iki talep biçiminde ölçülür

**Durum:** kabul edildi · 2026-12-12

## Bağlam

İş tarafının kolay çözümü pazaryerlerine stoğu eksik göstermektir. 1,5 saniyelik ani yükte talep stoktan çok fazla
olduğu için pazaryerleri yarışı kendi aralarında kaybeder: güvenlik stoğu fazla satışı azaltır ama satış kaçırmaz.
Satış kaçırması, talep yayıldığında ve stok olayları işlediğinde görünür. Tek bir yük biçimiyle ölçmek iddianın yarısını
saklardı.

## Karar

- Ana düğme ("100 eşzamanlı sipariş") hep 1,5 sn'lik ani yüktür; güvenlik stoğu anahtarı bu yükte açılıp kapanır.
- Kaydedici ayrıca güvenlik stoğunu 0, 1, 2 birimle; ani (1,5 sn) ve yayılmış (20 sn) talepte; katman 0, 1 ve 4'te
  40 tohum üzerinden ölçer. Arayüz bu tabloyu ayrı bir bölümde gösterir.

## Sonuçlar

- İki cümlelik özet ölçümden gelir: ani yükte fazla satışı azaltır ama bitirmez; yayılmış talepte fazla satışı bitirir
  ama birim kaçırır; doğru mimaride (katman 4) yalnız satış kaçırır.
