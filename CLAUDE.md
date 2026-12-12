# CLAUDE.md — LastOne

LastOne, aynı ürünün birden fazla pazaryerinde satıldığı ve stoğun merkezde (ERP'de) tutulduğu bir düzende **aşırı satışın
(oversell) nasıl oluştuğunu ve hangi kalıplarla bittiğini** canlı gösteren bir .NET laboratuvarıdır. Mert Eser'in
portfolyosundaki (merteser.online) "lab" işlerinden biridir. Amacı CV'deki kurumsal iddiaları (C#/.NET, DDD, event-driven
mimari, mesajlaşma, eşzamanlılık, test, Angular) herkesin okuyabileceği kodla kanıtlamaktır. Kod kalitesi bu yüzden ürünün
kendisidir: okunur, küçük parçalı, testli, her önemli karar `docs/adr/` altında gerekçeli.

## Çalışma düzeni

- Bu repoda tek bir Claude oturumu çalışır, dalı `lastone`.
- Orkestratör, Mert'in ana oturumudur: `session_01CjpbZQyZZEnitAZj5JwetK`. Sorular, engeller ve "PR hazır" haberleri oraya
  `send_message` ile gider. Mert'e doğrudan soru sorulmaz; orkestratör iletir. Beklerken engellenmeyen işe devam et.
- Küçük kararları kendin ver, `docs/gunluk.md`'ye yaz.

## Git

- Kendi dalında çalış, küçük ve anlamlı commit'ler at, sık push et.
- main'e yalnız PR ile girilir; PR'dan önce `git fetch origin main && git rebase origin/main` ve testler yeşil.
- PR'ı orkestratör birleştirir. Squash yok: commit geçmişi "nasıl yapıldı" hikâyesinin kanıtıdır.
- GitHub Actions yalnız PR'da ve main'de koşsun (gizli repoda dakikalar Mert'in kotasından gider).

## Dil

- Arayüz metinleri **Türkçe**; metinler tek bir yerde durur ki İngilizce sonra eklenebilsin.
  Türkçe karakterler her yerde doğru görünmeli. `text-transform: uppercase` kullanma.
- Kod, yorum, commit mesajı, log ve hata metinleri **İngilizce**.
- `README.md` Türkçe, en üstte üç dört cümlelik İngilizce özet.

## Uydurma ve gizlilik

- Pazaryerleri hayalidir: **Çarşı, Bedesten, Pasaj**. ERP de hayalidir: **Merkez**. Gerçek pazaryeri, ERP ürünü,
  şirket ya da müşteri adı kodda, metinde, örnek veride hiçbir yerde geçmez (Kargover, Trendex ve diğer işverenler dahil).
- Ölçülmemiş rakam yok: README, arayüz ve günlükteki her sayı bir koşudan ya da ölçümden gelir.

## Kişisel veri ve dış istek

Çerez, izleme kodu, analitik, üçüncü taraf script ve dış font isteği yok. Yazı tipleri pakete gömülür.

## Tasarım (portfolyo ile aynı dil)

| | Koyu tema | Açık tema |
| --- | --- | --- |
| Zemin | `#0B0F0E` | `#F8FAF9` |
| Başlık ve vurgulu metin | `#E7EEEA` | `#0E1412` |
| Gövde metni | `#9AA8A1` | `#4D5752` |
| Mono etiketler | `#7D8B84` | `#66716C` |
| Vurgu (tek renk) | `#6FD6AE` nane | `#0C6B53` koyu yeşil |
| Çizgi | `#1E2825` | `#DCE3E0` |

- Inter (başlıklar kalın, sıkı harf aralığı; gövde 16 px), JetBrains Mono (etiketler, sayaçlar, olay adları). Serif yok.
- Koyu tema önce; ilk açılışta sistem tercihi, seçim `localStorage`'da; açılışta tema yanıp sönmez.
- Hata ve fazla satış için tek bir uyarı rengi seç (iki temada da AA kontrastlı) ve yalnız orada kullan.
- Cam yüzeyler ölçülü; `prefers-reduced-transparency`'de düz zemin. `prefers-reduced-motion`'da akan mesaj animasyonu yerine
  adım adım özet.
- WCAG AA kontrast, görünür odak çerçevesi, klavyeyle tam kullanım, tek `h1`. Renk tek başına anlam taşımaz.

## Kalite

- `TreatWarningsAsErrors` açık. Senaryo koşucusu deterministiktir: aynı tohum ve senaryo, aynı olay dizisi.
- xUnit; eşzamanlılık davranışı testle kanıtlanır (her katmanda beklenen fazla satış davranışı).
- Arayüz için Playwright E2E. CI yeşil olmadan PR açılmaz.
- Bitti demeden önce tarayıcıda masaüstü ve telefon boyutunda, açık ve koyu temada bak.

## Ortam notları

- .NET 10 SDK kurulu (ortam ayarı kurar). Kurulu değilse: `apt-get install -y dotnet-sdk-10.0`.
- Bu ortamda Docker daemon yok. PostgreSQL 16 ve RabbitMQ 3.12 apt'ten kurulabilir (`postgresql`, `rabbitmq-server`).
  CI'da (GitHub Actions) servis konteynerleri ya da Testcontainers kullanılabilir.
- NuGet (api.nuget.org) ve npm erişilebilir. `builds.dotnet.microsoft.com` ve `azuresearch-*.nuget.org` kapalı.

## Yayın

Portfolyo sunucusu ortaktır ve kuralı açıktır: orada yeni süreç, konteyner ya da veritabanı açılmaz. Bu yüzden LastOne'ın
**ilk yayını tekrar oynatma modudur**: kaydedilmiş koşuları oynatan, tamamen statik bir arayüz. Bir alt yolda da
(`/lab/lastone/` gibi) çalışabilmelidir: base href derleme ayarıdır. Canlı mod `docker compose up` ile yerelde çalışır.
Sunucuya ya da başka bir yere yayın Mert'in kararıdır.

## Geliştirme günlüğü

`docs/gunluk.md`: her kilometre taşında tarih, ne yapıldı, ölçülen rakamlar (test sayısı, koşu sonuçları, paket boyutu,
çalışma süresi) ve yapay zekânın nerede hızlandırdığı, nerede düzeltme gerektiği. README'deki "Nasıl yapıldı" bölümü
buradan çıkar.
