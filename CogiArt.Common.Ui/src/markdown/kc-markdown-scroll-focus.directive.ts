// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Puts a box into the tab order while its content is wider than the box, so it can be scrolled with the keyboard, and takes it
 * out again when everything fits. Watches the size of the box and of its first child, which grows while an answer streams in.
 */
import { afterNextRender, DestroyRef, Directive, ElementRef, inject, signal } from '@angular/core';

@Directive({
  selector: '[kcMarkdownScrollFocus]',
  host: { '[attr.tabindex]': 'scrolls() ? 0 : null' },
})
export class KcMarkdownScrollFocusDirective {
  protected readonly scrolls = signal(false);

  constructor() {
    const box = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
    const destroyRef = inject(DestroyRef);
    afterNextRender(() => {
      if (typeof ResizeObserver === 'undefined') return;
      const observer = new ResizeObserver(() => this.scrolls.set(box.scrollWidth > box.clientWidth));
      observer.observe(box);
      if (box.firstElementChild) observer.observe(box.firstElementChild);
      destroyRef.onDestroy(() => observer.disconnect());
    });
  }
}
