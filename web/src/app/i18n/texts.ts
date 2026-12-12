import { EventKind, FaultKey, Level, MarketplaceKey, MessageKind, RunMetrics, Scenario, TraceEvent } from '../model/run';
import { fmt } from './format';

/**
 * Every piece of text the interface shows lives here, so a second language is one more object of this type.
 * Turkish first. No text is upper-cased by CSS: Turkish dotted and dotless i would break.
 */
export interface Texts {
  lang: string;
  app: { title: string; tagline: string; lead: string; skip: string };
  mode: { replay: string; live: string; replayHint: string; liveHint: string };
  theme: { toDark: string; toLight: string };
  names: { marketplaces: Record<MarketplaceKey, string>; merkez: string; broker: string };
  layers: { legend: string; names: Record<Level, string>; short: Record<Level, string> };
  safety: { label: string; hint: (units: number) => string };
  faults: { legend: string; names: Record<FaultKey, string>; short: (fault: FaultKey, s: Scenario) => string };
  controls: {
    run: (customers: number) => string;
    running: string;
    skipToEnd: string;
    speed: string;
    seed: string;
    busy: string;
    failed: string;
    readyRun: string;
  };
  metrics: {
    oversell: string;
    oversellHint: string;
    cancelled: string;
    cancelledHint: string;
    missed: string;
    missedHint: string;
    avgLatency: string;
    maxLatency: string;
    latencyHint: string;
    pending: string;
    confirmed: string;
    cancelledShort: string;
    rejected: string;
    turnedAway: string;
    lost: string;
    /** The same label split in two lines for narrow boxes. */
    lostTop: string;
    lostBottom: string;
    conflicts: string;
    skipped: string;
    outbox: string;
    available: string;
    reserved: string;
    version: string;
    shown: string;
  };
  topology: {
    heading: string;
    up: string;
    down: string;
    crashed: string;
    webhook: string;
    events: string;
    poll: string;
    figure: string;
    legendMessage: string;
    legendLost: string;
    legendDuplicate: string;
  };
  log: { heading: string; stepsHeading: string; empty: string; skipped: (from: number, to: number) => string };
  story: { heading: string; text: (level: Level, m: RunMetrics, s: Scenario) => string[] };
  comparison: {
    heading: string;
    lead: (seed: number, seeds: number) => string;
    layer: string;
    average: (seeds: number) => string;
    current: string;
    loading: string;
  };
  study: {
    heading: string;
    lead: (seeds: number) => string;
    load: string;
    burst: string;
    spread: string;
    units: string;
    takeaway: string;
  };
  real: {
    heading: string;
    lead: (store: string, transport: string) => string;
    level: string;
    duplicates: string;
    run: string;
    running: string;
    busy: string;
    reserved: string;
    confirmed: string;
    conflicts: string;
    skipped: string;
    delivered: string;
    elapsed: string;
    note: string;
  };
  about: { heading: string; paragraphs: string[]; docs: string };
  announce: (m: RunMetrics) => string;
  event: (e: TraceEvent) => string;
}

const mpNames: Record<MarketplaceKey, string> = { carsi: 'Çarşı', bedesten: 'Bedesten', pasaj: 'Pasaj' };

const messageNames: Record<MessageKind, string> = {
  bookSale: 'satış bildirimi',
  reserve: 'rezervasyon isteği',
  saleBooked: '“satış kaydedildi”',
  saleUnfulfillable: '“karşılanamıyor”',
  stockReserved: '“rezerve edildi”',
  reservationRejected: '“stok yok”',
  stockChanged: 'stok güncellemesi',
};

const infraNames: Record<string, string> = {
  sqlite: 'SQLite',
  postgres: 'PostgreSQL',
  memory: 'bellek içi kuyruk',
  rabbitmq: 'RabbitMQ',
};

const mp = (e: TraceEvent) => (e.m ? mpNames[e.m] : '');
const order = (e: TraceEvent) => `#${e.o}`;
const msg = (e: TraceEvent) => (e.mk ? messageNames[e.mk] : 'mesaj');

const eventTexts: Record<EventKind, (e: TraceEvent) => string> = {
  'order.turnedAway': (e) => `${mp(e)}: ${order(e)} stoğu 0 gördü, vazgeçti`,
  'order.placed': (e) => `${mp(e)}: ${order(e)} siparişi alındı, görünen stok ${e.s}`,
  'order.confirmed': (e) => `${mp(e)}: ${order(e)} müşteriye “satıldı” dendi`,
  'order.rejected': (e) => `${mp(e)}: ${order(e)} için müşteriye “stok yok” dendi`,
  'order.cancelled': (e) =>
    `${mp(e)}: ${order(e)} iptal edildi (${e.n === 'timeout' ? 'Merkez’den yanıt gelmedi' : 'Merkez karşılayamadı'})`,
  'order.unanswered': (e) => `${mp(e)}: ${order(e)} için Merkez’den hiç yanıt gelmedi`,
  'http.sent': (e) =>
    `${mp(e)} → Merkez: ${order(e)} ${msg(e)}${e.n === 'retry' ? ', yeniden gönderim' : ''}${e.d ? ', mükerrer' : ''}`,
  'http.received': (e) => `Merkez: ${order(e)} ${msg(e)} geldi`,
  'http.refused': (e) => `Merkez kapalı: ${mp(e)} ${order(e)} isteği geri döndü`,
  'http.timeout': (e) => `${mp(e)}: ${order(e)} için yanıt gelmedi, yeniden gönderilecek`,
  'merkez.committed': (e) => `Merkez kaydetti: ${order(e)} ${msg(e)} · satılabilir ${e.a}, versiyon ${e.v}`,
  'merkez.conflict': (e) => `Merkez: ${order(e)} versiyon ${e.v} çakıştı, stok yeniden okunuyor`,
  'merkez.duplicate': (e) => `Merkez: ${order(e)} mükerrer mesaj tanındı, atlandı`,
  'merkez.crashed': () => 'Merkez kaydettikten hemen sonra çöktü',
  'merkez.restarted': () => 'Merkez yeniden açıldı',
  'outbox.stored': (e) => `Outbox: ${e.c} bildirim stokla aynı işlemde kaydedildi`,
  'bus.published': (e) =>
    `Kuyruğa eklendi: ${msg(e)}${e.m ? ` → ${mp(e)}` : ' → tüm pazaryerleri'}${e.n === 'outbox' ? ' (outbox’tan)' : ''}`,
  'bus.lost': (e) => `Mesaj kuyruğu kapalı: ${msg(e)}${e.o ? ` (${order(e)})` : ''} kayboldu`,
  'bus.delivered': (e) => `${mp(e)}: ${msg(e)}${e.o ? ` (${order(e)})` : ''} ulaştı${e.d ? ', mükerrer' : ''}`,
  'broker.down': () => 'Mesaj kuyruğu durdu',
  'broker.up': () => 'Mesaj kuyruğu yeniden çalışıyor',
  'mp.stock': (e) => `${mp(e)}: görünen stok ${e.s} (${e.n === 'poll' ? 'stok sorgusuyla' : 'anlık bildirimle'})`,
};

const stageStory: Record<Level, (m: RunMetrics, s: Scenario) => string> = {
  0: (m, s) =>
    `Pazaryerleri Merkez’in stoğunu ${fmt.ms(s.timing.pollIntervalMs)}’de bir sorgulayıp kendi sayaçlarından sattı; ` +
    `Merkez siparişleri sonradan öğrendi. ${m.confirmed} müşteriye “satıldı” dendi, stokta ${s.initialStock} adet vardı.`,
  1: (m) =>
    `Merkez stok her değiştiğinde pazaryerlerine anında bildirim gönderdi; pazaryerleri sayaçlarını milisaniyeler ` +
    `içinde düzeltti. Ama bildirim yoldayken satış sürdü, geç gelen eski stok bilgisi de satışı yeniden açtı: ` +
    `${m.confirmed} onay.`,
  2: (m) =>
    `Pazaryerleri siparişi onaylamadan önce Merkez’de stok ayırttı; aynı anda gelen istekleri versiyon kontrolü ` +
    `sıraya koydu (${m.conflicts} çakışma yeniden denendi). Ama bildirim, rezervasyondan sonra ayrı bir adımda ` +
    `gönderiliyor: ${m.lostEvents} bildirim kayboldu.`,
  3: (m) =>
    `Bildirimler rezervasyonla aynı işlemde outbox tablosuna yazıldı ve mesaj kuyruğu hazır olunca gönderildi: ` +
    `${m.lostEvents} bildirim kayboldu. Ama aynı mesaj iki kez gelirse aynı sipariş için stok iki kez düşebilir: ` +
    `${m.doubleTakes} mükerrer stok düşümü.`,
  4: (m) =>
    `Merkez işlediği her mesajı aynı işlemde inbox tablosuna kaydetti ve mükerrer gelenleri atladı ` +
    `(${m.duplicatesSkipped} mükerrer mesaj). Outbox ile birlikte hiçbir bildirim kaybolmadı, hiçbir stok iki kez düşmedi.`,
};

const faultShort = (fault: FaultKey, s: Scenario): string => {
  switch (fault) {
    case 'none':
      return 'Her şey yolunda; yalnız ani talep var.';
    case 'brokerDown':
      return `Mesaj kuyruğu ${fmt.ms(s.faults.brokerDownAtMs)} sonra durur, ${fmt.ms(s.faults.brokerDownForMs)} kapalı kalır.`;
    case 'duplicate':
      return `Siparişlerin ve bildirimlerin yüzde ${Math.round(s.faults.duplicateChance * 100)}’i iki kez gelir.`;
    case 'delay':
      return 'Ağdaki her adım 0,8–2,5 sn yavaşlar; bazı istekler zaman aşımına uğrar ve yeniden gönderilir.';
    case 'consumerCrash':
      return `Merkez iki kez, kaydettikten hemen sonra çöker; ${fmt.ms(s.faults.restartMs)} sonra yeniden açılır.`;
  }
};

export const tr: Texts = {
  lang: 'tr',
  app: {
    title: 'LastOne',
    tagline: 'Son ürünü kime sattın?',
    lead:
      'Aynı ürün üç pazaryerinde satılıyor, stok Merkez’de (ERP): 5 adet. 100 müşteri aynı anda sipariş verince kaç ' +
      'kişiye “satıldı” denir? Yöntemleri sırayla aç; fazla satışın nasıl sıfıra indiğini ve her yöntemin neyi ' +
      'çözmediğini gör.',
    skip: 'İçeriğe geç',
  },
  mode: {
    replay: 'Kayıttan oynatma',
    live: 'Canlı',
    replayHint: 'Kayıtlı simülasyonlar oynatılıyor; sunucu yok.',
    liveHint: 'Simülasyonlar sunucuda şimdi hesaplanıyor.',
  },
  theme: { toDark: 'Koyu temaya geç', toLight: 'Açık temaya geç' },
  names: { marketplaces: mpNames, merkez: 'Merkez', broker: 'Mesaj kuyruğu' },
  layers: {
    legend: 'Aşama',
    names: {
      0: 'Aralıklı stok eşitleme',
      1: 'Anlık stok bildirimi',
      2: 'Satıştan önce rezervasyon',
      3: 'Outbox',
      4: 'Mükerrer mesaj kontrolü (inbox)',
    },
    short: {
      0: 'Pazaryerleri stoğu birkaç saniyede bir sorgular, aradaki satışları kendi sayacından yapar.',
      1: 'Stok değişince Merkez pazaryerlerine anında bildirim gönderir.',
      2: 'Pazaryeri siparişi onaylamadan önce Merkez’de stok ayırtır; aynı stoğa aynı anda yazmayı versiyon kontrolü engeller.',
      3: 'Kayıt ve bildirim aynı veritabanı işleminde yazılır; bildirim kaybolmaz, gecikse de gider.',
      4: 'Merkez işlediği mesajları kaydeder; aynı mesaj ikinci kez gelirse stoğu yeniden düşürmez.',
    },
  },
  safety: {
    label: 'Emniyet stoğu',
    hint: (units) => `Pazaryerlerine stoğu ${units} adet az göster`,
  },
  faults: {
    legend: 'Arıza',
    names: {
      none: 'Arıza yok',
      brokerDown: 'Mesaj kuyruğu durur',
      duplicate: 'Mesajlar mükerrer gelir',
      delay: 'Ağ yavaşlar',
      consumerCrash: 'Merkez çöker',
    },
    short: faultShort,
  },
  controls: {
    run: (customers) => `${customers} eşzamanlı sipariş`,
    running: 'Oynatılıyor…',
    skipToEnd: 'Sonuca geç',
    speed: 'Hız',
    seed: 'Senaryo numarası',
    busy: 'Sunucuda başka bir simülasyon oynatılıyor; bitince yeniden dene.',
    failed: 'Simülasyon başlatılamadı.',
    readyRun: 'Hazır bir simülasyonun sonucu gösteriliyor. Baştan izlemek için düğmeye bas.',
  },
  metrics: {
    oversell: 'Fazla satış',
    oversellHint: 'Müşteriye “satıldı” denen ama stokta olmayan ürün',
    cancelled: 'İptal edilen sipariş',
    cancelledHint: 'Alınıp sonra iptal edilen sipariş: müşteriyi doğrudan etkiler',
    missed: 'Kaçan satış',
    missedHint: 'Alıcı varken satılamadan stokta kalan ürün',
    avgLatency: 'Ortalama gecikme',
    maxLatency: 'En kötü gecikme',
    latencyHint: 'Siparişten Merkez’in kararı pazaryerine ulaşana kadar (sanal süre)',
    pending: 'simülasyon bitince',
    confirmed: 'onay',
    cancelledShort: 'iptal',
    rejected: 'ret',
    turnedAway: 'vazgeçen',
    lost: 'kaybolan bildirim',
    lostTop: 'kaybolan',
    lostBottom: 'bildirim',
    conflicts: 'çakışma',
    skipped: 'atlanan mükerrer mesaj',
    outbox: 'outbox’ta bekleyen',
    available: 'satılabilir',
    reserved: 'rezerve',
    version: 'versiyon',
    shown: 'görünen stok',
  },
  topology: {
    heading: 'Servisler ve mesajlar',
    up: 'çalışıyor',
    down: 'durdu',
    crashed: 'çöktü',
    webhook: 'webhook',
    events: 'bildirimler',
    poll: 'stok sorgulama',
    figure:
      'Solda üç pazaryeri, ortada mesaj kuyruğu, sağda Merkez (ERP). Siparişler webhook ile, yani pazaryerinin ' +
      'doğrudan HTTP çağrısıyla Merkez’e gelir; Merkez’in bildirimleri mesaj kuyruğu üzerinden pazaryerlerine gider.',
    legendMessage: 'mesaj',
    legendLost: 'kaybolan',
    legendDuplicate: 'mükerrer',
  },
  log: {
    heading: 'Olay günlüğü',
    stepsHeading: 'Adım adım özet',
    empty: 'Henüz bir şey olmadı.',
    skipped: (from, to) => `Bekleme süresi atlandı: ${fmt.clock(from)} → ${fmt.clock(to)}`,
  },
  story: {
    heading: 'Ne oldu?',
    text: (level, m, s) => {
      const lines = [stageStory[level](m, s)];
      lines.push(
        m.oversell > 0
          ? `Sonuç: ${m.oversell} fazla satış, ${m.cancelled} iptal, ${m.missedSales} kaçan satış.`
          : `Sonuç: fazla satış yok; ${m.cancelled} iptal, ${m.missedSales} kaçan satış.`,
      );
      if (s.safetyStock > 0) {
        lines.push(`Emniyet stoğu açık: pazaryerleri stoğu ${s.safetyStock} adet az gördü.`);
      }
      return lines;
    },
  },
  comparison: {
    heading: 'Aşamaları karşılaştır',
    lead: (seed, seeds) =>
      `Aynı müşteriler, aynı arıza; yalnız aşama değişiyor. Senaryo ${seed}; parantez içinde ${seeds} farklı ` +
      'senaryonun ortalaması.',
    layer: 'Aşama',
    average: (seeds) => `${seeds} farklı senaryonun ortalaması`,
    current: 'seçili',
    loading: 'Hesaplanıyor…',
  },
  study: {
    heading: 'Emniyet stoğu ne kazandırır, ne kaybettirir?',
    lead: (seeds) =>
      `İş tarafının kolay çözümü: pazaryerlerine stoğu olduğundan az göstermek. ${seeds} farklı senaryonun ortalaması; ` +
      'ani talepte 100 müşteri 1,5 sn içinde, zamana yayılmış talepte 20 sn içinde gelir.',
    load: 'Talep',
    burst: 'ani',
    spread: 'zamana yayılmış',
    units: 'Az gösterilen',
    takeaway:
      'Ani talepte fazla satışı azaltır ama bitirmez. Zamana yayılmış talepte fazla satışı bitirir ama ürün stokta ' +
      'kalır. Rezervasyon, outbox ve inbox varken (aşama 4) yalnız satış kaçırır.',
  },
  real: {
    heading: 'Gerçek altyapıda aynı yük',
    lead: (store, transport) =>
      'Simülasyon değil: 100 rezervasyon isteği gerçekten aynı anda, paralel olarak gönderilir. ' +
      `Veritabanı: ${infraNames[store] ?? store}, mesaj kuyruğu: ${infraNames[transport] ?? transport}. ` +
      'Hangi isteğin önce kaydedileceğini zamanlama belirler; değişmemesi gereken, fazla satışın sıfır kalmasıdır.',
    level: 'Aşama',
    duplicates: 'Her mesajı iki kez gönder',
    run: '100 gerçek istek gönder',
    running: 'İstekler gönderiliyor…',
    busy: 'Başka bir gerçek deneme sürüyor.',
    reserved: 'veritabanında rezerve',
    confirmed: 'onaylanan sipariş',
    conflicts: 'yeniden denenen versiyon çakışması',
    skipped: 'atlanan mükerrer mesaj',
    delivered: 'teslim edilen bildirim',
    elapsed: 'süre (gerçek)',
    note: 'Süre ve çakışma sayısı her denemede değişir; sunucunun o anki yüküne bağlıdır.',
  },
  about: {
    heading: 'Bu sayfa nasıl çalışıyor?',
    paragraphs: [
      'Her simülasyon sanal bir saatle çalışır ve bir senaryo numarasıyla başlar: aynı numara ve aynı ayarlar her ' +
        'seferinde aynı olayları üretir. Gecikmeler varsayımdır, ölçüm değil; süreler sanal milisaniyedir.',
      'Merkez’in kodu simülasyonda ve gerçek kurulumda aynıdır: stok kaydı, versiyon kontrolü, outbox ve inbox. ' +
        'Gerçek kurulum PostgreSQL ve RabbitMQ ile çalışır.',
      'Pazaryerleri (Çarşı, Bedesten, Pasaj) ve ERP (Merkez) hayalidir.',
    ],
    docs: 'Kayıt biçimi ve kararlar depodaki docs/ klasöründe.',
  },
  announce: (m) =>
    `Simülasyon bitti: ${m.oversell} fazla satış, ${m.cancelled} iptal, ${m.missedSales} kaçan satış, ` +
    `en kötü gecikme ${fmt.ms(m.maxLatencyMs)}.`,
  event: (e) => eventTexts[e.k](e),
};
