// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Keeps a key that is still held from confirming something: put it on a button or on a container that moves the focus to a
 * confirmation. A repeating Enter does nothing there, also not in a field (a textarea keeps its line breaks), and a Space release
 * activates a button only when that Space went down on the same button. It listens in the capture phase, so a held key does not
 * reach the handlers inside.
 */
import { DestroyRef, Directive, ElementRef, inject } from '@angular/core';

const ENTER_KEY = 'Enter';
const SPACE_KEY = ' ';
const BUTTONS = 'button, a[href], [role="button"], input[type="button"], input[type="submit"], input[type="reset"], input[type="checkbox"]';
const LINE_BREAKERS = 'textarea, [contenteditable]';

@Directive({ selector: '[kcRefuseHeldKey]' })
export class KcRefuseHeldKeyDirective {
  private pressed: EventTarget | null = null;

  constructor() {
    const host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
    const onKeyDown = (event: KeyboardEvent): void => this.keyDown(event);
    const onKeyUp = (event: KeyboardEvent): void => this.keyUp(event);
    host.addEventListener('keydown', onKeyDown, true);
    host.addEventListener('keyup', onKeyUp, true);
    inject(DestroyRef).onDestroy(() => {
      host.removeEventListener('keydown', onKeyDown, true);
      host.removeEventListener('keyup', onKeyUp, true);
    });
  }

  private keyDown(event: KeyboardEvent): void {
    const target = event.target as Element;
    const held = event.repeat && ((event.key === ENTER_KEY && !target.matches(LINE_BREAKERS)) || (event.key === SPACE_KEY && target.matches(BUTTONS)));
    if (held) {
      event.preventDefault();
      event.stopPropagation();
      return;
    }
    if (event.key === SPACE_KEY) this.pressed = target;
  }

  private keyUp(event: KeyboardEvent): void {
    if (event.key !== SPACE_KEY) return;
    const own = this.pressed === event.target;
    this.pressed = null;
    if (!own && (event.target as Element).matches(BUTTONS)) event.preventDefault();
  }
}
