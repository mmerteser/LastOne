import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { CatalogService } from '../data/catalog.service';
import { TEXTS } from '../i18n/texts.token';
import { fmt } from '../i18n/format';
import { RecordingIndex, SeedAverage } from '../model/run';

const UNITS = [0, 1, 2];

/** The business shortcut measured: oversell and missed sales for 0, 1 and 2 hidden units, two load shapes. */
@Component({
  selector: 'app-safety-study',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="card study" aria-labelledby="study-heading">
      <h2 id="study-heading" class="card-title">{{ t.study.heading }}</h2>
      @if (index(); as index) {
        <p class="card-lead">{{ t.study.lead(index.seeds) }}</p>
        <div class="table-scroll" tabindex="0" role="region" aria-labelledby="study-heading">
          <table class="stack-table">
            <thead>
              <tr>
                <th scope="col">{{ t.study.load }}</th>
                <th scope="col">{{ t.comparison.layer }}</th>
                @for (u of units; track u) {
                  <th scope="col" class="num">{{ t.study.units }}: {{ u }}</th>
                }
              </tr>
            </thead>
            <tbody>
              @for (row of rows(); track row.key) {
                <tr>
                  <th scope="row">{{ row.load === 'burst' ? t.study.burst : t.study.spread }}</th>
                  <td [attr.data-label]="t.comparison.layer"><span class="mono">{{ row.level }}</span> {{ t.layers.names[row.level] }}</td>
                  @for (cell of row.cells; track $index) {
                    <td class="num" [attr.data-label]="t.study.units + ': ' + units[$index]">
                      <span class="pair" [class.warn-text]="cell.oversell > 0">{{ t.metrics.oversell }} {{ dec(cell.oversell) }}</span>
                      <span class="pair">{{ t.metrics.missed }} {{ dec(cell.missedSales) }}</span>
                    </td>
                  }
                </tr>
              }
            </tbody>
          </table>
        </div>
        <p class="takeaway">{{ t.study.takeaway }}</p>
      }
    </section>
  `,
})
export class SafetyStudyComponent {
  protected readonly t = inject(TEXTS);
  protected readonly index = signal<RecordingIndex | null>(null);
  protected readonly units = UNITS;
  protected readonly dec = fmt.dec;
  protected readonly rows = computed(() => {
    const study = this.index()?.safetyStudy ?? [];
    const keys = [...new Set(study.map((a) => `${a.load}:${a.level}`))];
    return keys.map((key) => {
      const [load, level] = key.split(':');
      const cells = UNITS.map(
        (u) => study.find((a) => a.load === load && a.level === Number(level) && a.safetyStock === u) as SeedAverage,
      );
      return { key, load: load as SeedAverage['load'], level: cells[0].level, cells };
    });
  });

  constructor() {
    void inject(CatalogService)
      .loadIndex()
      .then((index) => this.index.set(index));
  }
}
