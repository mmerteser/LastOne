# 0004 · Depolama: simülasyonda bellek-içi, gerçek hatta SQLite ya da PostgreSQL

**Durum:** kabul edildi · 2026-12-12

## Bağlam

Canlı demo tek süreçte ve hafif çalışmalı; tam kurulum PostgreSQL kullanmalı. Simülasyonun deterministik kalması için
deponun da sanal saate uyması gerekir.

## Karar

- **Simülasyon:** `InMemoryMerkezStore`. SQL deposuyla aynı kurallara uyar: stok satırını versiyonu korur, inbox'ı birincil
  anahtar korur, bir yazma ya hep ya hiçtir. Okuma ile yazma arasındaki süreyi simülasyon ekler.
- **Gerçek hat, hafif kurulum:** EF Core ve SQLite (bellek-içi ya da dosya). Docker gerektirmez.
- **Gerçek hat, tam kurulum:** EF Core ve PostgreSQL 16.
- Versiyon sütunu bilerek açık bir `version` tamsayısıdır (PostgreSQL'in `xmin`'i ya da SQL Server'ın `rowversion`'ı
  değil): versiyonu alan modeli artırır, iki veritabanında da aynı biçimde çalışır, okuyan için görünürdür.
- Yazma, versiyonu koşul olarak taşıyan tek bir `UPDATE ... WHERE version = @beklenen` ile yapılır; etkilenen satır sıfırsa
  çakışmadır.

## Sonuçlar

- Simülasyonun bellek-içi deposu, SQL deposuyla aynı sözleşme testlerinden geçmelidir (kilometre taşı 4).
