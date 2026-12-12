import { ChangeDetectionStrategy, Component, OnInit, inject } from '@angular/core';
import { ComparisonComponent } from './components/comparison';
import { ControlsComponent } from './components/controls';
import { CountersComponent } from './components/counters';
import { EventLogComponent } from './components/event-log';
import { RealBurstComponent } from './components/real-burst';
import { SafetyStudyComponent } from './components/safety-study';
import { StoryComponent } from './components/story';
import { TopologyComponent } from './components/topology';
import { TEXTS } from './i18n/texts.token';
import { PlayerService } from './player/player.service';
import { ThemeService } from './ui/theme.service';

@Component({
  selector: 'app-root',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    ComparisonComponent,
    ControlsComponent,
    CountersComponent,
    EventLogComponent,
    RealBurstComponent,
    SafetyStudyComponent,
    StoryComponent,
    TopologyComponent,
  ],
  templateUrl: './app.html',
})
export class App implements OnInit {
  protected readonly t = inject(TEXTS);
  protected readonly player = inject(PlayerService);
  protected readonly theme = inject(ThemeService);

  ngOnInit(): void {
    void this.player.init();
  }
}
