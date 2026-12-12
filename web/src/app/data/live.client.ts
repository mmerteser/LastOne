import type { HubConnection } from '@microsoft/signalr';
import { RunMetrics, Scenario, Selection, TraceEvent } from '../model/run';
import { getJson } from './catalog.service';

export interface RunHeader {
  runId: string;
  scenario: Scenario;
  speed: number;
  totalEvents: number;
  durationMs: number;
}

export interface RunBatch {
  runId: string;
  virtualNow: number;
  events: TraceEvent[];
  skipped?: { fromMs: number; toMs: number };
}

export interface RunFinished {
  runId: string;
  metrics: RunMetrics;
  stopped: boolean;
}

export interface CurrentRun {
  header: RunHeader;
  eventsSoFar: TraceEvent[];
  metrics?: RunMetrics;
}

export interface LiveHandlers {
  started(header: RunHeader): void;
  batch(batch: RunBatch): void;
  finished(finished: RunFinished): void;
}

export interface ComparisonRow {
  level: number;
  metrics: RunMetrics;
}

export type StartOutcome = 'started' | 'busy' | 'failed';

/**
 * The live mode's connection to the server. The SignalR client is loaded only here, on demand, so the static
 * replay build never downloads it.
 */
export class LiveClient {
  private connection?: HubConnection;

  async connect(handlers: LiveHandlers): Promise<CurrentRun | null> {
    const signalR = await import('@microsoft/signalr');
    this.connection = new signalR.HubConnectionBuilder()
      .withUrl(new URL('hubs/runs', document.baseURI).toString())
      .withAutomaticReconnect()
      .build();
    this.connection.on('RunStarted', (h: RunHeader) => handlers.started(h));
    this.connection.on('Events', (b: RunBatch) => handlers.batch(b));
    this.connection.on('RunFinished', (f: RunFinished) => handlers.finished(f));
    await this.connection.start();
    return (await this.connection.invoke<CurrentRun | null>('Current')) ?? null;
  }

  async start(selection: Selection, seed: number, speed: number): Promise<StartOutcome> {
    const response = await fetch(new URL('api/runs', document.baseURI), {
      method: 'POST',
      headers: { 'content-type': 'application/json' },
      body: JSON.stringify({ ...selection, seed, speed }),
    });
    return response.ok ? 'started' : response.status === 409 ? 'busy' : 'failed';
  }

  compare(selection: Selection, seed: number): Promise<ComparisonRow[]> {
    return getJson<ComparisonRow[]>(
      `api/runs/compare?fault=${selection.fault}&safetyStock=${selection.safetyStock}&seed=${seed}`,
    );
  }
}
