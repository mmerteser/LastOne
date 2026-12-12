import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { TEXTS } from '../i18n/texts.token';
import { fmt } from '../i18n/format';
import { PlayerService } from '../player/player.service';

/** The big oversell number and the customer-impact numbers next to it. */
@Component({
  selector: 'app-counters',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @let w = player.world();
    @let m = player.metrics();
    <section class="counters" aria-labelledby="counters-heading">
      <h2 id="counters-heading" class="sr-only">{{ t.metrics.oversell }}</h2>
      <div class="card hero-counter" [class.alert]="oversell() > 0">
        <p class="counter-label">{{ t.metrics.oversell }}</p>
        <p class="counter-value hero-value" data-testid="oversell">{{ oversell() }}</p>
        <p class="counter-hint">{{ t.metrics.oversellHint }}</p>
        @if (w) {
          <p class="counter-detail">
            {{ w.confirmed }} {{ t.metrics.confirmed }} · {{ w.rejected }} {{ t.metrics.rejected }} ·
            {{ w.turnedAway }} {{ t.metrics.turnedAway }}
          </p>
        }
      </div>
      <dl class="card counter-grid">
        <div class="counter" [class.alert]="(w?.cancelled ?? 0) > 0">
          <dt class="counter-label">{{ t.metrics.cancelled }}</dt>
          <dd class="counter-value" data-testid="cancelled">{{ w?.cancelled ?? 0 }}</dd>
          <dd class="counter-hint">{{ t.metrics.cancelledHint }}</dd>
        </div>
        <div class="counter" [class.alert]="(m?.missedSales ?? 0) > 0">
          <dt class="counter-label">{{ t.metrics.missed }}</dt>
          <dd class="counter-value" data-testid="missed">{{ m ? m.missedSales : '–' }}</dd>
          <dd class="counter-hint">{{ m ? t.metrics.missedHint : t.metrics.pending }}</dd>
        </div>
        <div class="counter">
          <dt class="counter-label">{{ t.metrics.avgLatency }}</dt>
          <dd class="counter-value small" data-testid="avg-latency">{{ m ? ms(m.averageLatencyMs) : '–' }}</dd>
          <dd class="counter-hint">{{ m ? t.metrics.latencyHint : t.metrics.pending }}</dd>
        </div>
        <div class="counter">
          <dt class="counter-label">{{ t.metrics.maxLatency }}</dt>
          <dd class="counter-value small" data-testid="max-latency">{{ m ? ms(m.maxLatencyMs) : '–' }}</dd>
          <dd class="counter-hint">{{ m ? t.metrics.latencyHint : t.metrics.pending }}</dd>
        </div>
      </dl>
      <p class="sr-only" aria-live="polite">{{ player.announcement() }}</p>
    </section>
  `,
})
export class CountersComponent {
  protected readonly t = inject(TEXTS);
  protected readonly player = inject(PlayerService);
  protected readonly oversell = computed(() => this.player.world()?.oversell ?? 0);
  protected readonly ms = fmt.ms;
}
