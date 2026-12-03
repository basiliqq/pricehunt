import { Directive, ElementRef, effect, inject, input } from '@angular/core';

import { prefersReducedMotion } from '../util/motion';

const DURATION_MS = 900;
const FALLBACK_TINT = 'rgba(103, 80, 164, 0.18)';

/**
 * Briefly tints an element when the bound value changes, to draw the eye to what has just arrived.
 * It does nothing on first render: a row that starts out with a value is not news. Nor does it when the value
 * becomes `null` or `undefined`: something being cleared is not an arrival.
 *
 * Done with the Web Animations API on purpose. A CSS keyframe animation restarts whenever its element is
 * moved in the DOM, so re-ordering the list would make rows flash again for no reason.
 */
@Directive({ selector: '[appHighlightOnChange]' })
export class HighlightOnChange {
  readonly value = input.required<unknown>({ alias: 'appHighlightOnChange' });

  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
  private initialised = false;

  constructor() {
    effect(() => {
      const value = this.value();

      if (!this.initialised) {
        this.initialised = true;
        return;
      }

      if (value === null || value === undefined || prefersReducedMotion()) {
        return;
      }

      const tint = getComputedStyle(this.host).getPropertyValue('--highlight-color').trim() || FALLBACK_TINT;

      // Only the first keyframe is given, so the tint fades into whatever background the element has by itself.
      // Fading to "transparent" would take that background away from an element that has one, and give it back
      // in a single frame when the animation ends.
      this.host.animate([{ backgroundColor: tint, offset: 0 }], { duration: DURATION_MS, easing: 'ease-out' });
    });
  }
}
