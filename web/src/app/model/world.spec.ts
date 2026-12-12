import { describe, expect, it } from 'vitest';
import { applyEvents, initialWorld } from './world';

describe('world reducer', () => {
  it('counts oversell from confirmations against the initial stock', () => {
    let w = initialWorld({ initialStock: 1, safetyStock: 0 });
    w = applyEvents(
      w,
      [
        { t: 0, k: 'order.confirmed', m: 'carsi', o: 1 },
        { t: 1, k: 'order.confirmed', m: 'pasaj', o: 2 },
        { t: 2, k: 'order.cancelled', m: 'pasaj', o: 2, n: 'outOfStock' },
      ],
      1,
    );
    expect(w.oversell).toBe(1);
    expect(w.cancelled).toBe(1);
    expect(w.marketplaces.pasaj.cancelled).toBe(1);
  });

  it('starts marketplaces at the stock minus the safety stock and tracks the outbox', () => {
    let w = initialWorld({ initialStock: 5, safetyStock: 2 });
    expect(w.marketplaces.bedesten.shown).toBe(3);
    w = applyEvents(w, [{ t: 0, k: 'outbox.stored', c: 2 }, { t: 5, k: 'bus.published', n: 'outbox', mk: 'stockChanged' }], 5);
    expect(w.merkez.outboxPending).toBe(1);
  });

  it('does not change the state it was given', () => {
    const before = initialWorld({ initialStock: 5, safetyStock: 0 });
    applyEvents(before, [{ t: 0, k: 'broker.down' }], 5);
    expect(before.broker.down).toBe(false);
  });
});
