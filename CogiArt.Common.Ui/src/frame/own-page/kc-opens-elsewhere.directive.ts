// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * A field that shows its value and cannot be changed here: it looks as usual, is announced as read only, and a press on it opens the
 * place where it is changed. While there is no action the field works as usual.
 * @param kcOpensElsewhere - What a press does; null leaves the field alone
 * @param kcOpensElsewhereLabel - The translated words for that action, read with the field
 */
import { Directive, input } from '@angular/core';

const PASSING_KEYS: ReadonlySet<string> = new Set(['Tab', 'Escape', 'Shift', 'Control', 'Alt', 'Meta']);
const ACTING_KEYS: ReadonlySet<string> = new Set(['Enter', ' ']);

@Directive({
  selector: '[kcOpensElsewhere]',
  host: {
    '[attr.aria-readonly]': "kcOpensElsewhere() ? 'true' : null",
    '[attr.aria-description]': 'kcOpensElsewhere() ? kcOpensElsewhereLabel() : null',
    '(mousedown)': 'hold($event)',
    '(click)': 'press($event)',
    '(keydown)': 'key($event)',
  },
})
export class KcOpensElsewhereDirective {
  readonly kcOpensElsewhere = input<(() => void) | null>(null);
  readonly kcOpensElsewhereLabel = input('');

  protected hold(event: Event): void {
    if (this.kcOpensElsewhere()) event.preventDefault();
  }

  protected press(event: Event): void {
    const open = this.kcOpensElsewhere();
    if (!open) return;
    event.preventDefault();
    open();
  }

  protected key(event: KeyboardEvent): void {
    const open = this.kcOpensElsewhere();
    if (!open || PASSING_KEYS.has(event.key)) return;
    // Space on a box clicks it, which the click above takes.
    if (event.key === ' ' && (event.target as HTMLInputElement).type === 'checkbox') return;
    event.preventDefault();
    if (ACTING_KEYS.has(event.key)) open();
  }
}
