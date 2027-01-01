import { afterNextRender, ElementRef, inject, Injector } from '@angular/core';

/**
 * Moves the focus once the screen has drawn what changed, to the first of these selectors that is in it. To be called
 * where a screen is created.
 */
export function focusAfterRender(): (...selectors: string[]) => void {
  const host: HTMLElement = inject(ElementRef).nativeElement;
  const injector = inject(Injector);
  return (...selectors) =>
    afterNextRender(() => selectors.map((selector) => host.querySelector<HTMLElement>(selector)).find(Boolean)?.focus(), { injector });
}
