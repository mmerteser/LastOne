import { ChangeDetectionStrategy, Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { TEXTS } from '../i18n/texts.token';
import { MARKETPLACES, MarketplaceKey, TraceEvent } from '../model/run';
import { PlayerService } from '../player/player.service';
import { mediaQuery } from '../ui/media';
import { Box, Edge, narrowLayout, pathOf, pointOn, reverse, wideLayout } from './topology.layout';

type FlightKind = 'msg' | 'dup' | 'lost' | 'poll';

interface Flight {
  id: number;
  edge: Edge;
  kind: FlightKind;
  start: number;
}

interface FlightView {
  id: number;
  x: number;
  y: number;
  kind: FlightKind;
  opacity: number;
}

const FLIGHT_MS = 700;
const MAX_FLIGHTS = 60;

/**
 * The services as boxes and the messages between them as moving dots. With reduced motion the dots are not
 * drawn; the step-by-step summary takes their place.
 */
@Component({
  selector: 'app-topology',
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './topology.html',
})
export class TopologyComponent {
  protected readonly t = inject(TEXTS);
  protected readonly player = inject(PlayerService);
  protected readonly marketplaces = MARKETPLACES;
  protected readonly narrow = mediaQuery('(max-width: 640px)');
  private readonly reducedMotion = mediaQuery('(prefers-reduced-motion: reduce)');
  protected readonly layout = computed(() => (this.narrow() ? narrowLayout() : wideLayout()));
  protected readonly viewBox = computed(() => `0 0 ${this.layout().width} ${this.layout().height}`);
  protected readonly flights = signal<FlightView[]>([]);
  protected readonly path = pathOf;

  private active: Flight[] = [];
  private nextId = 0;
  private frame?: number;

  constructor() {
    const subscription = this.player.batches.subscribe((events) => this.launch(events));
    inject(DestroyRef).onDestroy(() => {
      subscription.unsubscribe();
      if (this.frame !== undefined) cancelAnimationFrame(this.frame);
    });
  }

  protected box(key: MarketplaceKey): Box {
    return this.layout().marketplaces[key];
  }

  private launch(events: readonly TraceEvent[]): void {
    if (this.reducedMotion() || document.hidden) {
      return;
    }

    const layout = this.layout();
    const now = performance.now();
    for (const e of events) {
      let edge: Edge | undefined;
      let kind: FlightKind = e.d ? 'dup' : 'msg';
      if (e.k === 'http.sent' && e.m) edge = layout.webhook[e.m];
      else if (e.k === 'bus.published') edge = layout.publish;
      else if (e.k === 'bus.lost') [edge, kind] = [layout.publish, 'lost'];
      else if (e.k === 'bus.delivered' && e.m) edge = layout.deliver[e.m];
      else if (e.k === 'mp.stock' && e.n === 'poll' && e.m) [edge, kind] = [reverse(layout.webhook[e.m]), 'poll'];
      if (edge) {
        this.active.push({ id: ++this.nextId, edge, kind, start: now });
      }
    }

    this.active = this.active.slice(-MAX_FLIGHTS);
    if (this.frame === undefined && this.active.length > 0) {
      this.frame = requestAnimationFrame((time) => this.tick(time));
    }
  }

  private tick(time: number): void {
    this.active = this.active.filter((f) => time - f.start < FLIGHT_MS);
    this.flights.set(
      this.active.map((f) => {
        const p = Math.max(0, Math.min(1, (time - f.start) / FLIGHT_MS));
        const at = pointOn(f.edge, f.kind === 'lost' ? Math.min(p * 1.4, 0.75) : p);
        return { id: f.id, x: at.x, y: at.y, kind: f.kind, opacity: f.kind === 'lost' ? 1 - p * 0.8 : 1 };
      }),
    );
    this.frame = this.active.length > 0 ? requestAnimationFrame((t) => this.tick(t)) : undefined;
  }
}
