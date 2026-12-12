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
  saleUnfulfillable: '“karşılanamaz”',
  stockReserved: '“rezerve edildi”',
  reservationRejected: '“stok yok”',
  stockChanged: 'stok değişti',
};

const infraNames: Record<string, string> = {
  sqlite: 'SQLite',
  postgres: 'PostgreSQL',
  memory: 'bellek-içi',
  rabbitmq: 'RabbitMQ',
};

const mp = (e: TraceEvent) => (e.m ? mpNames[e.m] : '');
const order = (e: TraceEvent) => `#${e.o}`;
const msg = (e: TraceEvent) => (e.mk ? messageNames[e.mk] : 'mesaj');

const eventTexts: Record<EventKind, (e: TraceEvent) => string> = {
  'order.turnedAway': (e) => `${mp(e)}: ${order(e)} stoğu 0 gördü, gitti`,
  'order.placed': (e) => `${mp(e)}: ${order(e)} siparişi alındı, gösterilen stok ${e.s}`,
  'order.confirmed': (e) => `${mp(e)}: ${order(e)} müşteriye “satıldı” dendi`,
  'order.rejected': (e) => `${mp(e)}: ${order(e)} için “stok yok” dendi`,
  'order.cancelled': (e) =>
    `${mp(e)}: ${order(e)} iptal edildi (${e.n === 'timeout' ? 'karar hiç gelmedi' : 'Merkez karşılayamadı'})`,
  'order.unanswered': (e) => `${mp(e)}: ${order(e)} için Merkez'den ses çıkmadı`,
  'http.sent': (e) =>
    `${mp(e)} → Merkez: ${order(e)} ${msg(e)}${e.n === 'retry' ? ', yeniden deneme' : ''}${e.d ? ', kopya' : ''}`,
  'http.received': (e) => `Merkez: ${order(e)} ${msg(e)} geldi`,
  'http.refused': (e) => `Merkez kapalı: ${mp(e)} ${order(e)} isteği geri döndü`,
  'http.timeout': (e) => `${mp(e)}: ${order(e)} için yanıt gelmedi, yeniden gönderilecek`,
  'merkez.committed': (e) =>
    `Merkez yazdı: ${order(e)} ${msg(e)} · kullanılabilir ${e.a}, sürüm ${e.v}`,
  'merkez.conflict': (e) => `Merkez: ${order(e)} sürüm ${e.v} çakıştı, yeniden okunuyor`,
  'merkez.duplicate': (e) => `Merkez: ${order(e)} tekrarı tanındı, atlandı`,
  'merkez.crashed': () => 'Merkez yazdıktan hemen sonra çöktü',
  'merkez.restarted': () => 'Merkez yeniden ayağa kalktı',
  'outbox.stored': (e) => `Outbox: ${e.c} olay stokla aynı işlemde yazıldı`,
  'bus.published': (e) =>
    `Taşıyıcıya verildi: ${msg(e)}${e.m ? ` → ${mp(e)}` : ' → herkese'}${e.n === 'outbox' ? ' (outbox)' : ''}`,
  'bus.lost': (e) => `Taşıyıcı kapalı: ${msg(e)}${e.o ? ` (${order(e)})` : ''} kayboldu`,
  'bus.delivered': (e) => `${mp(e)}: ${msg(e)}${e.o ? ` (${order(e)})` : ''} ulaştı${e.d ? ', kopya' : ''}`,
  'broker.down': () => 'Taşıyıcı durdu',
  'broker.up': () => 'Taşıyıcı geri geldi',
  'mp.stock': (e) => `${mp(e)}: gösterilen stok ${e.s} (${e.n === 'poll' ? 'çekerek' : 'olayla'})`,
};

const layerStory: Record<Level, (m: RunMetrics, s: Scenario) => string> = {
  0: (m, s) =>
    `Pazaryerleri Merkez'in stoğunu ${fmt.ms(s.timing.pollIntervalMs)} arayla çekip kendi sayaçlarından sattı; ` +
    `Merkez siparişleri sonradan öğrendi. ${m.confirmed} müşteriye “satıldı” dendi, rafta ${s.initialStock} birim vardı.`,
  1: (m) =>
    `Merkez her stok değişikliğini olay olarak yayınladı; pazaryerleri sayaçlarını milisaniyeler içinde düzeltti. ` +
    `Ama olay yoldayken satış sürdü, geç gelen eski stok da satışı yeniden açtı: ${m.confirmed} onay.`,
  2: (m) =>
    `Pazaryerleri onaydan önce Merkez'den birim ayırttı; aynı anda gelen istekleri sürüm denetimi sıraya koydu ` +
    `(${m.conflicts} çakışma yeniden denendi). Ama olay, rezervasyondan sonra ayrı bir adımda yayınlanıyor: ` +
    `${m.lostEvents} olay kayboldu.`,
  3: (m) =>
    `Olaylar rezervasyonla aynı işlemde outbox'a yazıldı ve taşıyıcı hazır olunca gönderildi: ${m.lostEvents} kayıp olay. ` +
    `Ama tekrar gelen mesaj aynı siparişe ikinci birim ayırabilir: ${m.doubleTakes} çift düşüm.`,
  4: (m) =>
    `Merkez işlediği mesaj kimliklerini aynı işlemde sakladı ve tekrarları atladı (${m.duplicatesSkipped} tekrar). ` +
    `Outbox ile birlikte hiçbir olay kaybolmadı, hiçbir birim iki kez düşmedi.`,
};

const faultShort = (fault: FaultKey, s: Scenario): string => {
  switch (fault) {
    case 'none':
      return 'Her şey yolunda; yalnız ani yük var.';
    case 'brokerDown':
      return `Taşıyıcı ${fmt.ms(s.faults.brokerDownAtMs)} sonra durur, ${fmt.ms(s.faults.brokerDownForMs)} kapalı kalır.`;
    case 'duplicate':
      return `Webhook'ların ve teslimlerin yüzde ${Math.round(s.faults.duplicateChance * 100)}'i iki kez gelir.`;
    case 'delay':
      return 'Her ağ adımı 0,8–2,5 sn yavaşlar; bazı istekler zaman aşımına uğrar ve yeniden gönderilir.';
    case 'consumerCrash':
      return `Merkez iki kez, yazdıktan hemen sonra çöker; ${fmt.ms(s.faults.restartMs)} sonra döner.`;
  }
};

export const tr: Texts = {
  lang: 'tr',
  app: {
    title: 'LastOne',
    tagline: 'Son ürünü kime sattınız?',
    lead:
      'Aynı ürün üç pazaryerinde satılıyor, stok merkezde: 5 adet. 100 müşteri aynı anda gelince kaç kişiye ' +
      '“satıldı” denir? Kalıpları tek tek açın, fazla satışın nasıl sıfıra indiğini ve her kalıbın neyi çözmediğini görün.',
    skip: 'İçeriğe geç',
  },
  mode: {
    replay: 'Tekrar oynatma',
    live: 'Canlı',
    replayHint: 'Kaydedilmiş koşular oynatılıyor; sunucu yok.',
    liveHint: 'Koşular sunucuda şimdi hesaplanıp akıyor.',
  },
  theme: { toDark: 'Koyu temaya geç', toLight: 'Açık temaya geç' },
  names: { marketplaces: mpNames, merkez: 'Merkez', broker: 'Taşıyıcı' },
  layers: {
    legend: 'Katman',
    names: {
      0: 'Saf senkron',
      1: 'Olayla stok yayını',
      2: 'Merkezi rezervasyon',
      3: 'Transactional outbox',
      4: 'Idempotent tüketici',
    },
    short: {
      0: 'Stok aralıklarla çekilir, satış önbellekten.',
      1: 'Stok değişince Merkez olay yayınlar.',
      2: 'Onaydan önce Merkez’de sürümlü rezervasyon.',
      3: 'Olay, rezervasyonla aynı işlemde yazılır.',
      4: 'Tekrar gelen mesaj stoğu iki kez düşürmez.',
    },
  },
  safety: {
    label: 'Güvenlik stoğu',
    hint: (units) => `Pazaryerlerine ${units} birim eksik göster`,
  },
  faults: {
    legend: 'Arıza',
    names: {
      none: 'Arıza yok',
      brokerDown: 'Taşıyıcı durur',
      duplicate: 'Mesaj çoğalır',
      delay: 'Gecikme',
      consumerCrash: 'Tüketici çöker',
    },
    short: faultShort,
  },
  controls: {
    run: (customers) => `${customers} eşzamanlı sipariş`,
    running: 'Oynuyor…',
    skipToEnd: 'Sona atla',
    speed: 'Hız',
    seed: 'Tohum',
    busy: 'Sunucuda başka bir koşu oynuyor; bitince yeniden deneyin.',
    failed: 'Koşu başlatılamadı.',
    readyRun: 'Hazır koşu gösteriliyor. Oynatmak için düğmeye basın.',
  },
  metrics: {
    oversell: 'Fazla satış',
    oversellHint: 'Müşteriye “satıldı” denen ama rafta olmayan ürün',
    cancelled: 'İptal edilen sipariş',
    cancelledHint: 'Alınıp sonra iptal edilen: müşteri etkisi',
    missed: 'Kaçan satış',
    missedHint: 'Talep varken rafta kalan birim',
    avgLatency: 'Ortalama gecikme',
    maxLatency: 'En kötü gecikme',
    latencyHint: 'Siparişten Merkez’in kararı ulaşana kadar (sanal süre)',
    pending: 'koşu bitince',
    confirmed: 'onay',
    cancelledShort: 'iptal',
    rejected: 'ret',
    turnedAway: 'dönen',
    lost: 'kayıp olay',
    conflicts: 'çakışma',
    skipped: 'atlanan tekrar',
    outbox: 'outbox',
    available: 'kullanılabilir',
    reserved: 'rezerve',
    version: 'sürüm',
    shown: 'gösterilen',
  },
  topology: {
    heading: 'Servisler ve mesajlar',
    up: 'çalışıyor',
    down: 'durdu',
    crashed: 'çöktü',
    webhook: 'webhook',
    events: 'olaylar',
    poll: 'çekme',
    figure:
      'Solda üç pazaryeri, ortada taşıyıcı, sağda Merkez. Siparişler webhook ile doğrudan Merkez’e, Merkez’in olayları ' +
      'taşıyıcı üzerinden pazaryerlerine gider.',
    legendMessage: 'mesaj',
    legendLost: 'kayıp',
    legendDuplicate: 'kopya',
  },
  log: {
    heading: 'Olay akışı',
    stepsHeading: 'Adım adım özet',
    empty: 'Henüz olay yok.',
    skipped: (from, to) => `Sessiz aralık atlandı: ${fmt.clock(from)} → ${fmt.clock(to)}`,
  },
  story: {
    heading: 'Ne oldu?',
    text: (level, m, s) => {
      const lines = [layerStory[level](m, s)];
      lines.push(
        m.oversell > 0
          ? `Sonuç: ${m.oversell} fazla satış, ${m.cancelled} iptal, ${m.missedSales} kaçan satış.`
          : `Sonuç: fazla satış yok; ${m.cancelled} iptal, ${m.missedSales} kaçan satış.`,
      );
      if (s.safetyStock > 0) {
        lines.push(`Güvenlik stoğu açık: pazaryerleri ${s.safetyStock} birim eksik gördü.`);
      }
      return lines;
    },
  },
  comparison: {
    heading: 'Katmanlar yan yana',
    lead: (seed, seeds) =>
      `Aynı müşteriler, aynı arıza; yalnız katman değişiyor. Tohum ${seed}; parantez içinde ${seeds} tohumun ortalaması.`,
    layer: 'Katman',
    average: (seeds) => `${seeds} tohum ortalaması`,
    current: 'seçili',
    loading: 'Hesaplanıyor…',
  },
  study: {
    heading: 'Güvenlik stoğu ne kazandırır, ne kaybettirir?',
    lead: (seeds) =>
      `İş tarafının kolay çözümü: pazaryerlerine stoğu eksik göstermek. ${seeds} tohumun ortalaması; ` +
      'ani talep 1,5 sn, yayılmış talep 20 sn içinde gelen 100 müşteri.',
    load: 'Talep',
    burst: 'ani',
    spread: 'yayılmış',
    units: 'Eksik gösterilen',
    takeaway:
      'Ani yükte fazla satışı azaltır ama bitirmez. Yayılmış talepte fazla satışı bitirir ama birim rafta kalır. ' +
      'Rezervasyon, outbox ve inbox varken (katman 4) yalnız satış kaçırır.',
  },
  real: {
    heading: 'Gerçek altyapıda aynı yük',
    lead: (store, transport) =>
      'Simülasyon değil: 100 rezervasyon isteği aynı anda, gerçek iş parçacıklarıyla gider. ' +
      `Veritabanı: ${infraNames[store] ?? store}, taşıyıcı: ${infraNames[transport] ?? transport}. ` +
      'Kimin kazanacağını zamanlama belirler; değişmemesi gereken, fazla satışın sıfır kalmasıdır.',
    level: 'Katman',
    duplicates: 'Her mesajı iki kez gönder',
    run: '100 gerçek istek',
    running: 'İstekler gidiyor…',
    busy: 'Başka bir gerçek koşu sürüyor.',
    reserved: 'veritabanında rezerve',
    confirmed: 'onaylanan sipariş',
    conflicts: 'yeniden denenen sürüm çakışması',
    skipped: 'atlanan tekrar',
    delivered: 'teslim edilen olay',
    elapsed: 'süre (gerçek)',
    note: 'Bu süre ve çakışma sayısı her koşuda değişir; sunucunun o anki yüküne bağlıdır.',
  },
  about: {
    heading: 'Bu sayfa nasıl çalışıyor?',
    paragraphs: [
      'Her koşu, sanal saatli ve tohumlu bir simülasyondur: aynı tohum ve senaryo her seferinde aynı olay dizisini verir. ' +
        'Gecikmeler varsayımdır, ölçüm değildir; süreler sanal milisaniyedir.',
      'Merkez’in kodu simülasyonda ve gerçek kurulumda aynıdır: stok aggregate’i, sürüm denetimi, outbox ve inbox. ' +
        'Gerçek kurulum PostgreSQL ve RabbitMQ ile çalışır.',
      'Pazaryerleri (Çarşı, Bedesten, Pasaj) ve ERP (Merkez) hayalidir.',
    ],
    docs: 'Kayıt biçimi ve kararlar depodaki docs/ klasöründe.',
  },
  announce: (m) =>
    `Koşu bitti: ${m.oversell} fazla satış, ${m.cancelled} iptal, ${m.missedSales} kaçan satış, ` +
    `en kötü gecikme ${fmt.ms(m.maxLatencyMs)}.`,
  event: (e) => eventTexts[e.k](e),
};
