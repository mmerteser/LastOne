import { DestroyRef, Signal, inject, signal } from '@angular/core';

/** A signal that follows a CSS media query. */
export function mediaQuery(query: string): Signal<boolean> {
  const list = window.matchMedia(query);
  const matches = signal(list.matches);
  const listener = (e: MediaQueryListEvent) => matches.set(e.matches);
  list.addEventListener('change', listener);
  inject(DestroyRef).onDestroy(() => list.removeEventListener('change', listener));
  return matches.asReadonly();
}
