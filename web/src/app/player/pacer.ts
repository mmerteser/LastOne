import { TraceEvent } from '../model/run';

/**
 * The same pacing rules as the server's Pacer (src/LastOne.Api/Runs/Pacer.cs): every 50 ms of real time the
 * virtual clock moves on by 50 × speed, and quiet stretches longer than 1.5 s are jumped over (and announced).
 */
export const TICK_MS = 50;
export const QUIET_THRESHOLD_MS = 1500;
export const LEAD_IN_MS = 300;

export interface PacedStep {
  virtualNow: number;
  batch: TraceEvent[];
  skipped?: { fromMs: number; toMs: number };
}

export class Pacer {
  private index = 0;
  private virtualNow = 0;

  constructor(
    private readonly events: readonly TraceEvent[],
    private readonly speed: () => number,
  ) {}

  get done(): boolean {
    return this.index >= this.events.length;
  }

  /** Advances one tick and returns what became due. */
  step(): PacedStep {
    this.virtualNow += Math.max(1, Math.round(TICK_MS * this.speed()));
    let skipped: PacedStep['skipped'];
    if (!this.done) {
      const next = this.events[this.index].t;
      if (next - this.virtualNow > QUIET_THRESHOLD_MS) {
        skipped = { fromMs: this.virtualNow, toMs: next - LEAD_IN_MS };
        this.virtualNow = next - LEAD_IN_MS;
      }
    }

    const start = this.index;
    while (!this.done && this.events[this.index].t <= this.virtualNow) {
      this.index++;
    }

    return { virtualNow: this.virtualNow, batch: this.events.slice(start, this.index), skipped };
  }

  /** Everything that is left, at once. */
  rest(): TraceEvent[] {
    const rest = this.events.slice(this.index);
    this.index = this.events.length;
    return rest;
  }
}
