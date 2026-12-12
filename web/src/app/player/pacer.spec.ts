import { describe, expect, it } from 'vitest';
import { TraceEvent } from '../model/run';
import { Pacer, QUIET_THRESHOLD_MS } from './pacer';

const at = (t: number): TraceEvent => ({ t, k: 'broker.up' });

describe('Pacer', () => {
  it('releases every event once, in order', () => {
    const events = [at(0), at(10), at(60), at(61), at(400)];
    const pacer = new Pacer(events, () => 1);
    const sent: TraceEvent[] = [];
    while (!pacer.done) sent.push(...pacer.step().batch);
    expect(sent).toEqual(events);
  });

  it('jumps over a quiet stretch and says so', () => {
    const pacer = new Pacer([at(0), at(30_000)], () => 1);
    pacer.step();
    const step = pacer.step();
    expect(step.skipped).toBeDefined();
    expect(step.skipped!.toMs - step.skipped!.fromMs).toBeGreaterThan(QUIET_THRESHOLD_MS);
  });

  it('follows speed changes while playing', () => {
    let speed = 0.1;
    const pacer = new Pacer([at(1000)], () => speed);
    expect(pacer.step().virtualNow).toBe(5);
    speed = 4;
    expect(pacer.step().virtualNow).toBe(205);
  });
});
