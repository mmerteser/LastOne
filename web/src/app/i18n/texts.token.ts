import { InjectionToken } from '@angular/core';
import { Texts, tr } from './texts';

/** The interface language. Only Turkish exists today; English is one more object of type Texts. */
export const TEXTS = new InjectionToken<Texts>('texts', { providedIn: 'root', factory: () => tr });
