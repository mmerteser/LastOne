import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { TEXTS } from '../i18n/texts.token';
import { PlayerService } from '../player/player.service';

/** Two sentences on what the selected layer did in this run, with the run's own numbers. */
@Component({
  selector: 'app-story',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="card story" aria-labelledby="story-heading">
      <h2 id="story-heading" class="card-title">
        {{ t.story.heading }}
        <span class="story-layer">{{ t.layers.legend }} {{ level() }} · {{ t.layers.names[level()] }}</span>
      </h2>
      @if (lines(); as lines) {
        @for (line of lines; track $index) {
          <p>{{ line }}</p>
        }
      } @else {
        <p class="muted">{{ t.metrics.pending }}…</p>
      }
    </section>
  `,
})
export class StoryComponent {
  protected readonly t = inject(TEXTS);
  private readonly player = inject(PlayerService);
  protected readonly level = computed(() => this.player.scenario()?.layers.level ?? this.player.selection().level);
  protected readonly lines = computed(() => {
    const m = this.player.metrics();
    const s = this.player.scenario();
    return m && s ? this.t.story.text(s.layers.level, m, s) : null;
  });
}
