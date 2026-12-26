// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/** The symbol of a kind of toast, in the stroke style of the role icons: a check, an i, a warning triangle. */
import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { KcToastKind } from './kc-toast-kind.type';

@Component({
  selector: 'kc-toast-icon',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `<svg
    xmlns="http://www.w3.org/2000/svg"
    viewBox="0 0 24 24"
    width="1.5em"
    height="1.5em"
    aria-hidden="true"
    fill="none"
    stroke="currentColor"
    stroke-width="1.75"
    stroke-linecap="round"
    stroke-linejoin="round"
    [attr.data-kind]="kind()"
  >
    @switch (kind()) {
      @case ('message') {
        <svg:circle cx="12" cy="12" r="9.5" />
        <svg:path d="M7.5 12.5l3 3 6-6.5" />
      }
      @case ('hint') {
        <svg:circle cx="12" cy="12" r="9.5" />
        <svg:path d="M12 11v6M12 7.5v.01" />
      }
      @default {
        <svg:path d="M12 3.5 2.5 20h19z" />
        <svg:path d="M12 9.5v5M12 17.3v.01" />
      }
    }
  </svg>`,
})
export class KcToastIconComponent {
  readonly kind = input.required<KcToastKind>();
}
