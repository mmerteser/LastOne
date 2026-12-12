# Kayıt biçimi (`lastone.run/1`)

Bir simülasyonun kaydı tek bir JSON belgesidir. Kayıttan oynatma modu bu belgeleri `runs/` klasöründen indirip oynatır; canlı
modda sunucu aynı olayları SignalR ile parça parça yollar ve simülasyon bitince kaydın tamamı `GET /api/runs/{runId}`
adresinden indirilebilir. Makinenin okuyacağı şema: [`schema/lastone.run.schema.json`](schema/lastone.run.schema.json).

```json
{
  "schema": "lastone.run/1",
  "scenario": { "seed": 42, "initialStock": 5, "customers": 100, "burstWindowMs": 1500,
                "layers": { "stockEvents": true, "centralReservation": true, "outbox": false, "inbox": false, "level": 2 },
                "safetyStock": 0, "fault": "brokerDown", "timing": { ... }, "faults": { ... } },
  "metrics":  { "oversell": 0, "cancelled": 16, "missedSales": 4, "averageLatencyMs": 28710, ... },
  "events":   [ { "t": 0, "k": "order.placed", "m": "carsi", "o": 1, "s": 4 }, ... ]
}
```

- `scenario`: simülasyonu belirleyen her şey; `seed` senaryo numarasıdır. Aynı `scenario` aynı `events` dizisini üretir (ADR 0001). Gecikme modeli
  (`timing`) ve arıza ayarları (`faults`) kayıtta durur ki sayıların hangi varsayımla çıktığı görülsün.
- `metrics`: ölçüler; tanımları ADR 0005'te.
- `events`: zamana göre sıralı olaylar. Süreler **sanal milisaniyedir**.

## Olay alanları

Alan adları kısadır, çünkü statik arayüz kayıtları indirir. Olmayan alan JSON'a yazılmaz.

| Alan | Anlam |
| --- | --- |
| `t` | Sanal zaman (ms) |
| `k` | Olay türü (aşağıda) |
| `m` | Pazaryeri: `carsi`, `bedesten`, `pasaj` |
| `o` | Sipariş (müşteri) numarası, 1'den başlar |
| `id` | Mesaj ya da bildirim numarası |
| `mk` | Mesaj türü: `bookSale`, `reserve`, `saleBooked`, `saleUnfulfillable`, `stockReserved`, `reservationRejected`, `stockChanged` |
| `a`, `r`, `v` | Merkez'de satılabilir ve rezerve adet, stok versiyonu |
| `s` | Pazaryerinin gösterdiği stok |
| `c` | Sayı (ör. outbox'a yazılan satır) |
| `n` | Neden ya da kaynak: `timeout`, `outOfStock`, `retry`, `poll`, `event`, `direct`, `outbox` |
| `d` | `true` ise mükerrer kopya |

## Olay türleri

| `k` | Ne oldu | Alanlar |
| --- | --- | --- |
| `order.turnedAway` | Müşteri stoğu 0 gördü, vazgeçti | `o m` |
| `order.placed` | Pazaryeri siparişi aldı, kendi sayacını düşürdü | `o m s` |
| `order.confirmed` | Müşteriye "satıldı" dendi | `o m` |
| `order.rejected` | Aşama 2+: "satıldı" denmeden "stok yok" dendi | `o m` |
| `order.cancelled` | Alınmış sipariş iptal edildi (`n`: `outOfStock` ya da `timeout`) | `o m n` |
| `order.unanswered` | Aşama 0–1: onaylı sipariş için Merkez'den hiç yanıt gelmedi | `o m` |
| `http.sent` | Pazaryeri webhook'u yolladı (`n: retry` yeniden gönderim, `d` mükerrer kopya) | `id o m mk n d` |
| `http.received` | Webhook Merkez'e ulaştı | `id o m mk` |
| `http.refused` | Merkez kapalıydı, istek reddedildi | `id o m` |
| `http.timeout` | Pazaryeri yanıt beklemekten vazgeçti; yeniden deneyecek | `id o m` |
| `merkez.committed` | Merkez işlemi kaydetti; `mk` kararı söyler | `id o m mk a r v` |
| `merkez.conflict` | Versiyon çakışması (iyimser kilitleme); stoğu yeniden okuyup tekrar dener | `id o v` |
| `merkez.duplicate` | Inbox mükerrer mesajı tanıdı ve atladı | `id o m` |
| `merkez.crashed` | Merkez kaydettikten hemen sonra çöktü | |
| `merkez.restarted` | Merkez yeniden açıldı | |
| `outbox.stored` | Bildirimler stokla aynı işlemde outbox'a yazıldı | `c` |
| `bus.published` | Bildirim mesaj kuyruğuna eklendi (`n`: `direct` ya da `outbox`; `m` yoksa tüm pazaryerlerine) | `id mk m o n` |
| `bus.lost` | Mesaj kuyruğu kapalıydı; outbox olmadığı için bildirim kayboldu | `id mk o` |
| `bus.delivered` | Bildirim bir pazaryerine ulaştı (`d` mükerrer kopya) | `id mk m o d` |
| `broker.down`, `broker.up` | Mesaj kuyruğu durdu, yeniden çalışıyor | |
| `mp.stock` | Pazaryerinde görünen stok değişti (`n`: `poll` stok sorgusu, `event` anlık bildirim) | `m s v n` |

## Dizin (`runs/index.json`, `lastone.index/1`)

Kaydedici (`dotnet run --project tools/LastOne.Recorder -- record`) 50 kaydın yanına bir dizin yazar:

- `recordings`: her kaydın dosya adı, aşaması, arızası, emniyet stoğu ve ölçüleri. Dosya adı
  `l{aşama}-{arıza}-g{emniyet stoğu}.json` biçimindedir (ör. `l3-brokerDown-g0.json`).
- `averages`: aynı ayarların 1..N senaryo numaralarıyla çalıştırılmasının ortalamaları (karşılaştırma tablosunda parantez içinde).
- `safetyStudy`: emniyet stoğunun ani ve zamana yayılmış talepte ölçümü (ADR 0006).

## Canlı akış (SignalR, `/hubs/runs`)

Simülasyon `POST /api/runs` ile başlar (`{"level":3,"fault":"duplicate","safetyStock":0,"seed":42,"speed":0.25}`); aynı
anda yalnız bir simülasyon oynar (meşgulse `409`), istemci adresi başına dakikada 12 başlatma (`429`). Sunucu bütün
istemcilere şunları yollar:

| Yöntem | Yük |
| --- | --- |
| `RunStarted` | `{ runId, scenario, speed, totalEvents, durationMs }` |
| `Events` | `{ runId, virtualNow, events: [...], skipped?: { fromMs, toMs } }` (her 50 ms'de bir parça) |
| `RunFinished` | `{ runId, metrics, stopped }` |

Bekleme süreleri (1,5 sn'den uzun boşluklar) atlanır ve `skipped` ile duyurulur; statik oynatıcı aynı kuralı uygular.
Ortaya bağlanan istemci, kaçırdıklarını hub'ın `Current()` yöntemiyle alır.
