import { Injectable } from '@angular/core';
import { RecordingIndex, RunRecord, Selection, recordingFile } from '../model/run';

export type Mode = 'replay' | 'live';

/** Loads the recordings that ship with the static build (and the mode switch, config.json). */
@Injectable({ providedIn: 'root' })
export class CatalogService {
  private index?: Promise<RecordingIndex>;
  private readonly records = new Map<string, Promise<RunRecord>>();

  async mode(): Promise<Mode> {
    try {
      const config = await getJson<{ mode?: string }>('config.json');
      return config.mode === 'live' ? 'live' : 'replay';
    } catch {
      return 'replay';
    }
  }

  loadIndex(): Promise<RecordingIndex> {
    this.index ??= getJson<RecordingIndex>('runs/index.json');
    return this.index;
  }

  loadRecording(selection: Selection): Promise<RunRecord> {
    const file = recordingFile(selection);
    let record = this.records.get(file);
    if (!record) {
      record = getJson<RunRecord>(`runs/${file}`);
      record.catch(() => this.records.delete(file));
      this.records.set(file, record);
    }

    return record;
  }
}

/** Relative to the base href, so the app works under a sub-path such as /lab/lastone/. */
export async function getJson<T>(path: string, init?: RequestInit): Promise<T> {
  const response = await fetch(new URL(path, document.baseURI), init);
  if (!response.ok) {
    throw new Error(`${path}: HTTP ${response.status}`);
  }

  return (await response.json()) as T;
}
