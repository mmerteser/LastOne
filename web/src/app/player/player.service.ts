import { Injectable, inject, signal } from '@angular/core';
import { Subject } from 'rxjs';
import { CatalogService, Mode } from '../data/catalog.service';
import { LiveClient, RunBatch, RunHeader } from '../data/live.client';
import { TEXTS } from '../i18n/texts.token';
import { RunMetrics, RunRecord, Scenario, Selection, TraceEvent } from '../model/run';
import { WorldState, applyEvents, initialWorld } from '../model/world';
import { Pacer, TICK_MS } from './pacer';

export type Tone = 'normal' | 'good' | 'warn' | 'muted';

export interface LogEntry {
  id: number;
  t: number;
  text: string;
  tone: Tone;
  /** Part of the short step-by-step summary shown instead of the animation when motion is reduced. */
  step: boolean;
}

export type Status = 'loading' | 'ready' | 'playing' | 'finished' | 'busy' | 'failed';

const LOG_LIMIT = 150;
const WARN = new Set(['order.cancelled', 'order.unanswered', 'bus.lost', 'merkez.crashed', 'broker.down', 'http.timeout']);
const GOOD = new Set(['order.confirmed', 'merkez.restarted', 'broker.up']);
const MUTED = new Set(['order.turnedAway', 'mp.stock', 'http.received', 'bus.delivered']);
const STEPS = new Set([
  'order.confirmed',
  'order.rejected',
  'order.cancelled',
  'order.unanswered',
  'merkez.committed',
  'merkez.duplicate',
  'merkez.crashed',
  'merkez.restarted',
  'bus.lost',
  'broker.down',
  'broker.up',
  'http.timeout',
]);

/**
 * Plays a run, from a recording (replay) or from the server (live), and keeps what the screen needs as
 * signals: the folded world state, a log, and the final metrics.
 */
@Injectable({ providedIn: 'root' })
export class PlayerService {
  private readonly catalog = inject(CatalogService);
  private readonly texts = inject(TEXTS);
  private live?: LiveClient;
  private timer?: ReturnType<typeof setInterval>;
  private pacer?: Pacer;
  private playing?: RunRecord;
  private liveRunId?: string;
  private logId = 0;
  private generation = 0;

  readonly mode = signal<Mode>('replay');
  readonly selection = signal<Selection>({ level: 0, fault: 'none', safetyStock: 0 });
  readonly seed = signal(42);
  readonly speed = signal(0.25);
  readonly status = signal<Status>('loading');
  readonly scenario = signal<Scenario | null>(null);
  readonly world = signal<WorldState | null>(null);
  readonly log = signal<LogEntry[]>([]);
  readonly metrics = signal<RunMetrics | null>(null);
  /** True while the screen shows the end of a ready recording that has not been played. */
  readonly showingReadyRun = signal(true);
  readonly announcement = signal('');
  /** Each batch of events as it plays, for the message animation. */
  readonly batches = new Subject<readonly TraceEvent[]>();

  async init(): Promise<void> {
    const mode = await this.catalog.mode();
    this.mode.set(mode);
    if (mode === 'live') {
      await this.connectLive();
    }

    if (this.status() === 'loading') {
      await this.showReady();
    }
  }

  select(change: Partial<Selection>): void {
    this.selection.update((s) => ({ ...s, ...change }));
    if (this.status() !== 'playing') {
      void this.showReady();
    }
  }

  /** Shows the end state of the recording for the current selection, without playing it. */
  async showReady(): Promise<void> {
    const generation = ++this.generation;
    this.stopTimer();
    try {
      const record = await this.catalog.loadRecording(this.selection());
      if (generation !== this.generation) {
        return;
      }

      this.reset(record.scenario);
      this.apply(record.events, false);
      this.metrics.set(record.metrics);
      this.showingReadyRun.set(true);
      this.status.set('ready');
    } catch {
      this.status.set('failed');
    }
  }

  async play(): Promise<void> {
    if (this.mode() === 'live') {
      const outcome = await this.live!.start(this.selection(), this.seed(), this.speed());
      if (outcome !== 'started') {
        this.status.set(outcome);
      }

      return; // the server's RunStarted resets the screen for every connected client
    }

    const generation = ++this.generation;
    this.stopTimer();
    const record = await this.catalog.loadRecording(this.selection());
    if (generation !== this.generation) {
      return;
    }

    this.reset(record.scenario);
    this.showingReadyRun.set(false);
    this.status.set('playing');
    this.playing = record;
    this.pacer = new Pacer(record.events, () => this.speed());
    this.timer = setInterval(() => {
      const step = this.pacer!.step();
      if (step.skipped) {
        this.addSkip(step.skipped.fromMs, step.skipped.toMs);
      }

      this.apply(step.batch, true);
      if (this.pacer!.done) {
        this.finish(record.metrics);
      }
    }, TICK_MS);
  }

  skipToEnd(): void {
    if (this.pacer && this.playing && this.status() === 'playing') {
      this.apply(this.pacer.rest(), false);
      this.finish(this.playing.metrics);
    }
  }

  private async connectLive(): Promise<void> {
    this.live = new LiveClient();
    try {
      const current = await this.live.connect({
        started: (h) => this.onLiveStarted(h),
        batch: (b) => this.onLiveBatch(b),
        finished: (f) => {
          if (f.runId === this.liveRunId) {
            this.finish(f.metrics);
          }
        },
      });
      if (current && !current.metrics) {
        this.onLiveStarted(current.header);
        this.apply(current.eventsSoFar, false);
      }
    } catch {
      // Without the hub the page still works as a replay.
      this.mode.set('replay');
    }
  }

  private onLiveStarted(header: RunHeader): void {
    this.generation++;
    this.stopTimer();
    this.liveRunId = header.runId;
    const s = header.scenario;
    this.selection.set({ level: s.layers.level, fault: s.fault, safetyStock: s.safetyStock });
    this.seed.set(s.seed);
    this.reset(s);
    this.showingReadyRun.set(false);
    this.status.set('playing');
  }

  private onLiveBatch(batch: RunBatch): void {
    if (batch.runId !== this.liveRunId) {
      return;
    }

    if (batch.skipped) {
      this.addSkip(batch.skipped.fromMs, batch.skipped.toMs);
    }

    this.apply(batch.events, true);
  }

  private reset(scenario: Scenario): void {
    this.scenario.set(scenario);
    this.world.set(initialWorld(scenario));
    this.log.set([]);
    this.metrics.set(null);
    this.announcement.set('');
  }

  private apply(events: readonly TraceEvent[], animate: boolean): void {
    const scenario = this.scenario();
    const world = this.world();
    if (!scenario || !world || events.length === 0) {
      return;
    }

    this.world.set(applyEvents(world, events, scenario.initialStock));
    const entries = events.map((e) => this.entry(e));
    this.log.update((log) => [...log, ...entries].slice(-LOG_LIMIT));
    if (animate) {
      this.batches.next(events);
    }
  }

  private entry(e: TraceEvent): LogEntry {
    const tone: Tone = WARN.has(e.k) ? 'warn' : GOOD.has(e.k) ? 'good' : MUTED.has(e.k) ? 'muted' : 'normal';
    return { id: ++this.logId, t: e.t, text: this.texts.event(e), tone, step: STEPS.has(e.k) };
  }

  private addSkip(fromMs: number, toMs: number): void {
    const entry: LogEntry = {
      id: ++this.logId,
      t: fromMs,
      text: this.texts.log.skipped(fromMs, toMs),
      tone: 'muted',
      step: true,
    };
    this.log.update((log) => [...log, entry].slice(-LOG_LIMIT));
  }

  private finish(metrics: RunMetrics): void {
    this.stopTimer();
    this.metrics.set(metrics);
    this.status.set('finished');
    this.announcement.set(this.texts.announce(metrics));
  }

  private stopTimer(): void {
    if (this.timer !== undefined) {
      clearInterval(this.timer);
      this.timer = undefined;
    }

    this.pacer = undefined;
  }
}
