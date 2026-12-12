import { ChangeDetectionStrategy, Component, computed, effect, inject, signal } from '@angular/core';
import { CatalogService } from '../data/catalog.service';
import { LiveClient } from '../data/live.client';
import { TEXTS } from '../i18n/texts.token';
import { fmt } from '../i18n/format';
import { LEVELS, Level, RecordingIndex, RunMetrics, SeedAverage } from '../model/run';
import { PlayerService } from '../player/player.service';

interface Row {
  level: Level;
  metrics: RunMetrics;
  average?: SeedAverage;
}

/** Every layer for the selected fault, side by side: same customers, only the layer changes. */
@Component({
  selector: 'app-comparison',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="card comparison" aria-labelledby="comparison-heading">
      <h2 id="comparison-heading" class="card-title">{{ t.comparison.heading }}</h2>
      @if (index(); as index) {
        <p class="card-lead">
          {{ t.faults.names[player.selection().fault] }}{{ player.selection().safetyStock > 0 ? ' · ' + t.safety.label : '' }}.
          {{ t.comparison.lead(seed(), index.seeds) }}
        </p>
      }
      <div class="table-scroll" tabindex="0" role="region" aria-labelledby="comparison-heading">
        <table class="stack-table">
          <thead>
            <tr>
              <th scope="col">{{ t.comparison.layer }}</th>
              <th scope="col" class="num">{{ t.metrics.oversell }}</th>
              <th scope="col" class="num">{{ t.metrics.cancelled }}</th>
              <th scope="col" class="num">{{ t.metrics.missed }}</th>
              <th scope="col" class="num">{{ t.metrics.avgLatency }}</th>
              <th scope="col" class="num">{{ t.metrics.maxLatency }}</th>
            </tr>
          </thead>
          <tbody>
            @for (row of rows(); track row.level) {
              <tr [class.current]="row.level === player.selection().level"
                  [attr.aria-current]="row.level === player.selection().level ? 'true' : null">
                <th scope="row">
                  <button type="button" class="row-button" [disabled]="player.status() === 'playing'"
                          (click)="player.select({ level: row.level })">
                    <span class="mono">{{ row.level }}</span> {{ t.layers.names[row.level] }}
                  </button>
                  @if (row.level === player.selection().level) {
                    <span class="sr-only">({{ t.comparison.current }})</span>
                  }
                </th>
                <td class="num" [class.warn-text]="row.metrics.oversell > 0" [attr.data-label]="t.metrics.oversell">
                  {{ row.metrics.oversell }}@if (row.average) {<span class="avg"> ({{ dec(row.average.oversell) }})</span>}
                </td>
                <td class="num" [class.warn-text]="row.metrics.cancelled > 0" [attr.data-label]="t.metrics.cancelled">
                  {{ row.metrics.cancelled }}@if (row.average) {<span class="avg"> ({{ dec(row.average.cancelled) }})</span>}
                </td>
                <td class="num" [attr.data-label]="t.metrics.missed">
                  {{ row.metrics.missedSales }}@if (row.average) {<span class="avg"> ({{ dec(row.average.missedSales) }})</span>}
                </td>
                <td class="num" [attr.data-label]="t.metrics.avgLatency">{{ ms(row.metrics.averageLatencyMs) }}</td>
                <td class="num" [attr.data-label]="t.metrics.maxLatency">{{ ms(row.metrics.maxLatencyMs) }}</td>
              </tr>
            } @empty {
              <tr><td colspan="6">{{ t.comparison.loading }}</td></tr>
            }
          </tbody>
        </table>
      </div>
    </section>
  `,
})
export class ComparisonComponent {
  protected readonly t = inject(TEXTS);
  protected readonly player = inject(PlayerService);
  private readonly catalog = inject(CatalogService);
  private readonly live = new LiveClient();
  protected readonly index = signal<RecordingIndex | null>(null);
  private readonly liveRows = signal<Row[] | null>(null);
  protected readonly seed = computed(() => (this.player.mode() === 'live' ? this.player.seed() : (this.index()?.seed ?? 42)));
  protected readonly dec = fmt.dec;
  protected readonly ms = fmt.ms;

  protected readonly rows = computed<Row[]>(() => {
    const index = this.index();
    const { fault, safetyStock } = this.player.selection();
    if (!index) {
      return [];
    }

    if (this.seed() !== index.seed) {
      return this.liveRows() ?? [];
    }

    return LEVELS.map((level) => ({
      level,
      metrics: index.recordings.find((r) => r.level === level && r.fault === fault && r.safetyStock === safetyStock)!
        .metrics,
      average: index.averages.find((a) => a.level === level && a.fault === fault && a.safetyStock === safetyStock),
    }));
  });

  constructor() {
    void this.catalog.loadIndex().then((index) => this.index.set(index));
    effect(() => {
      const index = this.index();
      const selection = this.player.selection();
      const seed = this.seed();
      if (index && seed !== index.seed) {
        this.liveRows.set(null);
        void this.live
          .compare(selection, seed)
          .then((rows) => this.liveRows.set(rows.map((r) => ({ level: r.level as Level, metrics: r.metrics }))))
          .catch(() => this.liveRows.set([]));
      }
    });
  }
}
