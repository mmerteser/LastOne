/** The recording format (docs/kayit-semasi.md). Field names are short on the wire; see the table there. */

export type MarketplaceKey = 'carsi' | 'bedesten' | 'pasaj';
export const MARKETPLACES: readonly MarketplaceKey[] = ['carsi', 'bedesten', 'pasaj'];

export type FaultKey = 'none' | 'brokerDown' | 'duplicate' | 'delay' | 'consumerCrash';
export const FAULTS: readonly FaultKey[] = ['none', 'brokerDown', 'duplicate', 'delay', 'consumerCrash'];

export const LEVELS = [0, 1, 2, 3, 4] as const;
export type Level = (typeof LEVELS)[number];

export type EventKind =
  | 'order.turnedAway'
  | 'order.placed'
  | 'order.confirmed'
  | 'order.rejected'
  | 'order.cancelled'
  | 'order.unanswered'
  | 'http.sent'
  | 'http.received'
  | 'http.refused'
  | 'http.timeout'
  | 'merkez.committed'
  | 'merkez.conflict'
  | 'merkez.duplicate'
  | 'merkez.crashed'
  | 'merkez.restarted'
  | 'outbox.stored'
  | 'bus.published'
  | 'bus.lost'
  | 'bus.delivered'
  | 'broker.down'
  | 'broker.up'
  | 'mp.stock';

export type MessageKind =
  | 'bookSale'
  | 'reserve'
  | 'saleBooked'
  | 'saleUnfulfillable'
  | 'stockReserved'
  | 'reservationRejected'
  | 'stockChanged';

export type Note = 'timeout' | 'outOfStock' | 'retry' | 'poll' | 'event' | 'direct' | 'outbox';

export interface TraceEvent {
  t: number;
  k: EventKind;
  m?: MarketplaceKey;
  o?: number;
  id?: number;
  mk?: MessageKind;
  a?: number;
  r?: number;
  v?: number;
  s?: number;
  c?: number;
  n?: Note;
  d?: true;
}

export interface RunMetrics {
  customers: number;
  turnedAway: number;
  placed: number;
  confirmed: number;
  rejected: number;
  cancelled: number;
  unanswered: number;
  oversell: number;
  missedSales: number;
  averageLatencyMs: number;
  maxLatencyMs: number;
  lostEvents: number;
  duplicateDeliveries: number;
  conflicts: number;
  duplicatesSkipped: number;
  doubleTakes: number;
  durationMs: number;
}

export interface Scenario {
  seed: number;
  initialStock: number;
  customers: number;
  burstWindowMs: number;
  layers: { stockEvents: boolean; centralReservation: boolean; outbox: boolean; inbox: boolean; level: Level };
  safetyStock: number;
  fault: FaultKey;
  timing: { pollIntervalMs: number; orderTimeoutMs: number; clientTimeoutMs: number };
  faults: { brokerDownAtMs: number; brokerDownForMs: number; duplicateChance: number; restartMs: number };
}

export interface RunRecord {
  schema: 'lastone.run/1';
  scenario: Scenario;
  metrics: RunMetrics;
  events: TraceEvent[];
}

export interface RecordingEntry {
  file: string;
  level: Level;
  fault: FaultKey;
  safetyStock: number;
  metrics: RunMetrics;
}

export interface SeedAverage {
  level: Level;
  fault: FaultKey;
  safetyStock: number;
  load: 'burst' | 'spread';
  burstWindowMs: number;
  oversell: number;
  cancelled: number;
  missedSales: number;
  averageLatencyMs: number;
  maxLatencyMs: number;
  runsWithOversell: number;
}

export interface RecordingIndex {
  schema: 'lastone.index/1';
  seed: number;
  seeds: number;
  recordings: RecordingEntry[];
  averages: SeedAverage[];
  safetyStudy: SeedAverage[];
}

/** What the user picked: a scenario the replay has a recording for. */
export interface Selection {
  level: Level;
  fault: FaultKey;
  safetyStock: number;
}

export const recordingFile = (s: Selection): string => `l${s.level}-${s.fault}-g${s.safetyStock}.json`;
