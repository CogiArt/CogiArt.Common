// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * A note with a marker dot (a list of notes or drafts). Painted in the colour of the text around it and decorative, so the control that holds it carries the accessible name.
 */
import { ChangeDetectionStrategy, Component } from '@angular/core';

@Component({
  selector: 'kc-icon-notes',
  styleUrl: './kc-frame-icon.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `<svg
    xmlns="http://www.w3.org/2000/svg"
    viewBox="0 0 24 24"
    width="24"
    height="24"
    aria-hidden="true"
    focusable="false"
  >
    <g fill-rule="evenodd">
      <path fill="currentColor" d="M13.2070325,4 C13.0721672,4.47683179 13,4.97998812 13,5.5 C13,8.53756612 15.4624339,11 18.5,11 C19.0200119,11 19.5231682,10.9278328 20,10.7929675 L20,17 C20,18.6568542 18.6568542,20 17,20 L7,20 C5.34314575,20 4,18.6568542 4,17 L4,7 C4,5.34314575 5.34314575,4 7,4 L13.2070325,4 Z" />
      <circle fill="currentColor" opacity="0.3" cx="18.5" cy="5.5" r="2.5" />
    </g>
  </svg>`,
})
export class KcIconNotesComponent {}
