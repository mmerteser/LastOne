import { MARKETPLACES, MarketplaceKey, MessageKind, Scenario, TraceEvent } from './run';

/** What the screen shows at a moment of a run, folded from the events so far. */
export interface MarketplaceView {
  shown: number;
  placed: number;
  confirmed: number;
  rejected: number;
  cancelled: number;
  turnedAway: number;
}

export interface WorldState {
  now: number;
  marketplaces: Record<MarketplaceKey, MarketplaceView>;
  merkez: {
    available: number;
    reserved: number;
    version: number;
    down: boolean;
    outboxPending: number;
    conflicts: number;
    duplicatesSkipped: number;
  };
  broker: { down: boolean; lost: number };
  confirmed: number;
  cancelled: number;
  rejected: number;
  unanswered: number;
  turnedAway: number;
  /** Customers told "sold" beyond the units that exist; final as soon as confirmations stop. */
  oversell: number;
}

export function initialWorld(scenario: Pick<Scenario, 'initialStock' | 'safetyStock'>): WorldState {
  const shown = Math.max(0, scenario.initialStock - scenario.safetyStock);
  const marketplaces = Object.fromEntries(
    MARKETPLACES.map((m) => [m, { shown, placed: 0, confirmed: 0, rejected: 0, cancelled: 0, turnedAway: 0 }]),
  ) as Record<MarketplaceKey, MarketplaceView>;
  return {
    now: 0,
    marketplaces,
    merkez: {
      available: scenario.initialStock,
      reserved: 0,
      version: 0,
      down: false,
      outboxPending: 0,
      conflicts: 0,
      duplicatesSkipped: 0,
    },
    broker: { down: false, lost: 0 },
    confirmed: 0,
    cancelled: 0,
    rejected: 0,
    unanswered: 0,
    turnedAway: 0,
    oversell: 0,
  };
}

/** Applies a batch of events. Returns a new state object; the old one is not touched. */
export function applyEvents(state: WorldState, events: readonly TraceEvent[], initialStock: number): WorldState {
  if (events.length === 0) {
    return state;
  }

  const next: WorldState = structuredClone(state);
  for (const e of events) {
    apply(next, e);
  }

  next.oversell = Math.max(0, next.confirmed - initialStock);
  return next;
}

function apply(w: WorldState, e: TraceEvent): void {
  w.now = e.t;
  const mp = e.m ? w.marketplaces[e.m] : undefined;
  switch (e.k) {
    case 'order.turnedAway':
      w.turnedAway++;
      if (mp) mp.turnedAway++;
      break;
    case 'order.placed':
      if (mp) {
        mp.placed++;
        mp.shown = e.s ?? mp.shown;
      }
      break;
    case 'order.confirmed':
      w.confirmed++;
      if (mp) mp.confirmed++;
      break;
    case 'order.rejected':
      w.rejected++;
      if (mp) mp.rejected++;
      break;
    case 'order.cancelled':
      w.cancelled++;
      if (mp) mp.cancelled++;
      break;
    case 'order.unanswered':
      w.unanswered++;
      break;
    case 'merkez.committed':
      w.merkez.available = e.a ?? w.merkez.available;
      w.merkez.reserved = e.r ?? w.merkez.reserved;
      w.merkez.version = e.v ?? w.merkez.version;
      break;
    case 'merkez.conflict':
      w.merkez.conflicts++;
      break;
    case 'merkez.duplicate':
      w.merkez.duplicatesSkipped++;
      break;
    case 'merkez.crashed':
      w.merkez.down = true;
      break;
    case 'merkez.restarted':
      w.merkez.down = false;
      break;
    case 'outbox.stored':
      w.merkez.outboxPending += e.c ?? 0;
      break;
    case 'bus.published':
      if (e.n === 'outbox') w.merkez.outboxPending = Math.max(0, w.merkez.outboxPending - 1);
      break;
    case 'bus.lost':
      w.broker.lost++;
      break;
    case 'broker.down':
      w.broker.down = true;
      break;
    case 'broker.up':
      w.broker.down = false;
      break;
    case 'mp.stock':
      if (mp) mp.shown = e.s ?? mp.shown;
      break;
    default:
      break;
  }
}

/** Messages that change stock decisions, for colouring and filtering. */
export const VERDICTS: readonly MessageKind[] = ['saleBooked', 'saleUnfulfillable', 'stockReserved', 'reservationRejected'];
