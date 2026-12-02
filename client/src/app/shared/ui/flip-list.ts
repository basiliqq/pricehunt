import { Directive, ElementRef, afterRenderEffect, inject, input } from '@angular/core';

import { prefersReducedMotion } from '../util/motion';

const DURATION_MS = 320;
const EASING = 'cubic-bezier(0.2, 0, 0, 1)';

/**
 * Makes a re-ordered list glide instead of jump (the FLIP technique: First, Last, Invert, Play).
 *
 * After Angular has moved the DOM nodes of a keyed `@for` into their new order, each child that ended up
 * somewhere else is given a transform that puts it back where it was a moment ago, and that transform is then
 * animated away. Layout changes in one step; the eye sees a smooth move.
 *
 * Only `transform` is animated, so the browser composites the animation without layout or paint work.
 *
 * Usage: `<ol [appFlipList]="rows()"> @for (row of rows(); track row.id) { <li>…</li> } </ol>`
 */
@Directive({ selector: '[appFlipList]' })
export class FlipList {
  /** The list being rendered. A change of this value is what triggers a measurement. */
  readonly items = input.required<readonly unknown[]>({ alias: 'appFlipList' });

  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;

  /** Where layout placed each child after the previous render, relative to the host. */
  private readonly lastTops = new WeakMap<Element, number>();
  private readonly running = new WeakMap<Element, Animation>();

  constructor() {
    // Runs after rendering, and again only when `items` has changed: exactly when the order may be different.
    afterRenderEffect(() => {
      this.items();
      this.animateMoves();
    });
  }

  private animateMoves(): void {
    const children = Array.from(this.host.children);
    const hostTop = this.host.getBoundingClientRect().top;
    const top = (element: Element) => element.getBoundingClientRect().top - hostTop;

    // Reads and writes are batched in turns, so the browser recalculates layout once, not once per row.

    // 1. Where every row is on screen right now, including an animation that is still in flight.
    const visualTops = children.map(top);

    // 2. Stop those animations, so that the next read reports pure layout.
    for (const child of children) {
      this.running.get(child)?.cancel();
    }

    // 3. Where layout puts every row in the new order.
    const layoutTops = children.map(top);

    const animate = !prefersReducedMotion();

    children.forEach((child, index) => {
      const previousTop = this.lastTops.get(child);
      this.lastTops.set(child, layoutTops[index]);

      // A row that has just been created has no earlier position to come from.
      if (previousTop === undefined || !animate) {
        return;
      }

      // If a move was interrupted, start from where the row actually was, not from where it was heading.
      const interruptedOffset = visualTops[index] - layoutTops[index];
      const distance = previousTop + interruptedOffset - layoutTops[index];

      if (Math.abs(distance) < 0.5) {
        return;
      }

      this.running.set(
        child,
        child.animate([{ transform: `translateY(${distance}px)` }, { transform: 'translateY(0)' }], {
          duration: DURATION_MS,
          easing: EASING,
        }),
      );
    });
  }
}
