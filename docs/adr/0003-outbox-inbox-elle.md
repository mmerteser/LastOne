# 0003 · Outbox ve inbox kütüphanesiz; paket lisansları

**Durum:** kabul edildi · 2026-12-12

## Bağlam

Lab'ın amacı kalıpların nasıl çalıştığını göstermek. Bir mesajlaşma kütüphanesi outbox ve inbox'ı birkaç satır
yapılandırmanın arkasına saklar. Ayrıca bazı yaygın kütüphanelerin yeni sürümleri ticari lisansa geçti.

## Karar

- **Outbox:** `OrderIntakeHandler.CommitAsync` stok satırını, olayları ve inbox kaydını tek işlemde yazar
  (`IMerkezStore.CommitAsync`). `OutboxRelay` bekleyen kayıtları eskiden yeniye yayınlar; taşıyıcı reddederse durur,
  kayıtlar tabloda kalır. Kayıt, taşıyıcı kabul ettikten sonra "yayınlandı" işaretlenir: arada çökme olursa olay ikinci
  kez gider (en az bir kez). Tüketiciler bu yüzden tekrarı kaldırır.
- **Inbox:** işlenen mesaj kimliği aynı işlemde yazılır ve birincil anahtardır. Önce bir okuma denetimi yapılır; ama iki
  kopya aynı anda işlenirken ikisi de denetimi geçebilir. Asıl koruma yazma anındaki anahtar çakışmasıdır
  (`DuplicateMessageException`). Bunun testi `Two_copies_in_flight_together_are_caught_at_commit_by_the_inbox_key`.
- Inbox, outbox'sız yetmez: çökme yazmayla yayın arasına düşerse yeniden deneme "zaten işlendi" diye atlanır ve olay
  hiç gitmez. Bunun da testi var (`An_inbox_without_an_outbox_turns_a_crash_into_a_silent_loss`).
- Mesajlaşma kütüphanesi (MassTransit, NServiceBus, Wolverine ...) kullanılmaz.

## Paketler ve lisansları

| Paket | Nerede | Lisans |
| --- | --- | --- |
| .NET 10, ASP.NET Core, SignalR, EF Core | her yer | MIT |
| Microsoft.EntityFrameworkCore.Sqlite | hafif kurulum | MIT |
| Npgsql.EntityFrameworkCore.PostgreSQL | tam kurulum | PostgreSQL License |
| RabbitMQ.Client | tam kurulum | Apache 2.0 / MPL 2.0 (ikili) |
| xunit.v3 | testler | Apache 2.0 |
| Microsoft.AspNetCore.Mvc.Testing | API testleri | MIT |
| Angular, @microsoft/signalr | arayüz | MIT |
| @fontsource-variable/inter, @fontsource-variable/jetbrains-mono | arayüz (gömülü yazı tipi) | OFL 1.1 |
| @playwright/test | E2E | Apache 2.0 |

Bilerek kaçınılanlar: FluentAssertions (8. sürümden beri ticari), MassTransit (9. sürümden beri ticari).
