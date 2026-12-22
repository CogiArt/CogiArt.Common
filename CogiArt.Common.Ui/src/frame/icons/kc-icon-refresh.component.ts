// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Two arrows in a circle (a fetch or a run). Painted in the colour of the text around it and decorative, so the control that holds it carries the accessible name.
 */
import { ChangeDetectionStrategy, Component } from '@angular/core';

@Component({
  selector: 'kc-icon-refresh',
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
    <g fill="none" stroke="currentColor" stroke-width="1.5" stroke-linecap="round" stroke-linejoin="round">
      <polyline points="23 4 23 10 17 10" />
      <polyline points="1 20 1 14 7 14" />
      <path d="M3.51 9a9 9 0 0 1 14.85-3.36L23 10" />
      <path d="M20.49 15a9 9 0 0 1-14.85 3.36L1 14" />
    </g>
  </svg>`,
})
export class KcIconRefreshComponent {}
