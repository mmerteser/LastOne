import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { getJson } from '../data/catalog.service';
import { TEXTS } from '../i18n/texts.token';
import { fmt } from '../i18n/format';
import { Level } from '../model/run';

interface RealBurstResult {
  store: string;
  transport: string;
  level: number;
  requests: number;
  stock: number;
  reservedInDatabase: number;
  confirmedOrders: number;
  oversell: number;
  doubleTakes: number;
  conflicts: number;
  duplicatesSkipped: number;
  eventsDelivered: number;
  elapsedMs: number;
}

/** Live mode only: the same burst against the real database and transport, not the simulation. */
@Component({
  selector: 'app-real-burst',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="card real" aria-labelledby="real-heading">
      <h2 id="real-heading" class="card-title">{{ t.real.heading }}</h2>
      @if (info(); as info) {
        <p class="card-lead">{{ t.real.lead(info.store, info.transport) }}</p>
      }
      <div class="control-row">
        <label class="inline-field">
          <span class="field-label">{{ t.real.level }}</span>
          <select [value]="level()" (change)="level.set(+$any($event.target).value)">
            @for (l of realLevels; track l) {
              <option [value]="l" [selected]="level() === l">{{ l }} · {{ t.layers.names[l] }}</option>
            }
          </select>
        </label>
        <label class="inline-field">
          <input type="checkbox" [checked]="duplicates()" (change)="duplicates.set($any($event.target).checked)" />
          <span>{{ t.real.duplicates }}</span>
        </label>
        <button type="button" class="secondary" [disabled]="running()" (click)="run()">
          {{ running() ? t.real.running : t.real.run }}
        </button>
      </div>
      <p class="status" role="status">{{ message() }}</p>
      @if (result(); as r) {
        <dl class="real-grid">
          <div [class.alert]="r.oversell > 0"><dt>{{ t.metrics.oversell }}</dt><dd class="counter-value small">{{ r.oversell }}</dd></div>
          <div><dt>{{ t.real.reserved }}</dt><dd class="counter-value small">{{ r.reservedInDatabase }} / {{ r.stock }}</dd></div>
          <div><dt>{{ t.real.confirmed }}</dt><dd class="counter-value small">{{ r.confirmedOrders }}</dd></div>
          <div><dt>{{ t.real.conflicts }}</dt><dd class="counter-value small">{{ r.conflicts }}</dd></div>
          <div><dt>{{ t.real.skipped }}</dt><dd class="counter-value small">{{ r.duplicatesSkipped }}</dd></div>
          <div><dt>{{ t.real.delivered }}</dt><dd class="counter-value small">{{ r.eventsDelivered }}</dd></div>
          <div><dt>{{ t.real.elapsed }}</dt><dd class="counter-value small">{{ ms(r.elapsedMs) }}</dd></div>
        </dl>
        <p class="muted">{{ t.real.note }}</p>
      }
    </section>
  `,
})
export class RealBurstComponent {
  protected readonly t = inject(TEXTS);
  protected readonly info = signal<{ store: string; transport: string } | null>(null);
  protected readonly realLevels: readonly Level[] = [2, 3, 4];
  protected readonly level = signal(4);
  protected readonly duplicates = signal(false);
  protected readonly running = signal(false);
  protected readonly message = signal('');
  protected readonly result = signal<RealBurstResult | null>(null);
  protected readonly ms = fmt.ms;

  constructor() {
    void getJson<{ store: string; transport: string }>('api/real').then((i) => this.info.set(i)).catch(() => undefined);
  }

  protected async run(): Promise<void> {
    this.running.set(true);
    this.message.set('');
    try {
      const response = await fetch(new URL('api/real/burst', document.baseURI), {
        method: 'POST',
        headers: { 'content-type': 'application/json' },
        body: JSON.stringify({ level: this.level(), duplicates: this.duplicates() }),
      });
      if (response.ok) {
        this.result.set((await response.json()) as RealBurstResult);
      } else {
        this.message.set(response.status === 409 ? this.t.real.busy : this.t.controls.failed);
      }
    } catch {
      this.message.set(this.t.controls.failed);
    } finally {
      this.running.set(false);
    }
  }
}
