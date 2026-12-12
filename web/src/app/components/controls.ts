import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { TEXTS } from '../i18n/texts.token';
import { fmt } from '../i18n/format';
import { FAULTS, FaultKey, LEVELS, Level } from '../model/run';
import { PlayerService } from '../player/player.service';

const SAFETY_UNITS = 2;

/** Layer ladder, safety stock, fault, speed and the big button. Native inputs only: keyboard works as usual. */
@Component({
  selector: 'app-controls',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="card controls" aria-labelledby="controls-heading">
      <h2 id="controls-heading" class="sr-only">{{ t.layers.legend }}, {{ t.faults.legend }}</h2>
      <fieldset class="segmented layers">
        <legend class="field-label">{{ t.layers.legend }}</legend>
        @for (level of levels; track level) {
          <label class="segment" [class.selected]="player.selection().level === level">
            <input type="radio" name="level" [value]="level" [checked]="player.selection().level === level"
                   [disabled]="playing()" (change)="player.select({ level })" />
            <span class="segment-number">{{ level }}</span>
            <span class="segment-name">{{ ' ' + t.layers.names[level] }}</span>
          </label>
        }
      </fieldset>
      <p class="layer-hint">{{ t.layers.short[player.selection().level] }}</p>

      <div class="control-row">
        <fieldset class="segmented faults">
          <legend class="field-label">{{ t.faults.legend }}</legend>
          @for (fault of faults; track fault) {
            <label class="segment compact" [class.selected]="player.selection().fault === fault">
              <input type="radio" name="fault" [value]="fault" [checked]="player.selection().fault === fault"
                     [disabled]="playing()" (change)="player.select({ fault })" />
              <span class="segment-name">{{ t.faults.names[fault] }}</span>
            </label>
          }
        </fieldset>

        <div class="toggle-field">
          <span class="field-label" id="safety-label">{{ t.safety.label }}</span>
          <label class="switch">
            <input type="checkbox" role="switch" aria-labelledby="safety-label" [attr.aria-describedby]="'safety-hint'"
                   [checked]="player.selection().safetyStock > 0" [disabled]="playing()"
                   (change)="toggleSafety($any($event.target).checked)" />
            <span class="switch-track" aria-hidden="true"></span>
            <span id="safety-hint" class="switch-text">{{ t.safety.hint(safetyUnits) }}</span>
          </label>
        </div>
      </div>
      @if (player.scenario(); as s) {
        <p class="fault-hint">{{ t.faults.short(player.selection().fault, s) }}</p>
      }

      <div class="control-row actions">
        <button type="button" class="primary" (click)="player.play()" [disabled]="playing()">
          {{ playing() ? t.controls.running : t.controls.run(customers()) }}
        </button>
        @if (player.mode() === 'replay' && playing()) {
          <button type="button" class="secondary" (click)="player.skipToEnd()">{{ t.controls.skipToEnd }}</button>
        }
        <label class="inline-field">
          <span class="field-label">{{ t.controls.speed }}</span>
          <select [value]="player.speed()" (change)="player.speed.set(+$any($event.target).value)"
                  [disabled]="player.mode() === 'live' && playing()">
            @for (s of speeds; track s) {
              <option [value]="s" [selected]="player.speed() === s">{{ speedLabel(s) }}</option>
            }
          </select>
        </label>
        @if (player.mode() === 'live') {
          <label class="inline-field">
            <span class="field-label">{{ t.controls.seed }}</span>
            <input class="seed" type="number" min="1" max="1000000" inputmode="numeric" [value]="player.seed()"
                   [disabled]="playing()" (change)="setSeed($any($event.target).value)" />
          </label>
        }
      </div>
      <p class="status" role="status">
        @switch (player.status()) {
          @case ('busy') { {{ t.controls.busy }} }
          @case ('failed') { {{ t.controls.failed }} }
          @case ('ready') { {{ t.controls.readyRun }} }
        }
      </p>
    </section>
  `,
})
export class ControlsComponent {
  protected readonly t = inject(TEXTS);
  protected readonly player = inject(PlayerService);
  protected readonly levels: readonly Level[] = LEVELS;
  protected readonly faults: readonly FaultKey[] = FAULTS;
  protected readonly speeds = [0.1, 0.25, 1, 4];
  protected readonly safetyUnits = SAFETY_UNITS;
  protected readonly playing = computed(() => this.player.status() === 'playing');
  protected readonly customers = computed(() => this.player.scenario()?.customers ?? 100);
  protected readonly speedLabel = fmt.speed;

  protected toggleSafety(on: boolean): void {
    this.player.select({ safetyStock: on ? SAFETY_UNITS : 0 });
  }

  protected setSeed(value: string): void {
    const seed = Math.trunc(Number(value));
    if (seed >= 1 && seed <= 1_000_000) {
      this.player.seed.set(seed);
    }
  }
}
