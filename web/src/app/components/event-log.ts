import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { TEXTS } from '../i18n/texts.token';
import { fmt } from '../i18n/format';
import { PlayerService } from '../player/player.service';
import { mediaQuery } from '../ui/media';

const SHOWN = 60;

/**
 * The event stream as text, newest first. With reduced motion it becomes the step-by-step summary: only the
 * steps that decide the outcome, instead of moving dots.
 */
@Component({
  selector: 'app-event-log',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="card log" aria-labelledby="log-heading">
      <h2 id="log-heading" class="card-title">{{ stepsOnly() ? t.log.stepsHeading : t.log.heading }}</h2>
      @if (entries().length === 0) {
        <p class="log-empty">{{ t.log.empty }}</p>
      } @else {
        <ol class="log-list" reversed>
          @for (e of entries(); track e.id) {
            <li class="log-entry" [class]="'tone-' + e.tone">
              <span class="log-time">{{ clock(e.t) }}</span>
              <span class="log-text">{{ e.tone === 'warn' ? '⚠ ' : '' }}{{ e.text }}</span>
            </li>
          }
        </ol>
      }
    </section>
  `,
})
export class EventLogComponent {
  protected readonly t = inject(TEXTS);
  private readonly player = inject(PlayerService);
  protected readonly stepsOnly = mediaQuery('(prefers-reduced-motion: reduce)');
  protected readonly entries = computed(() => {
    const log = this.player.log();
    const chosen = this.stepsOnly() ? log.filter((e) => e.step) : log;
    return chosen.slice(-SHOWN).reverse();
  });
  protected readonly clock = fmt.clock;
}
