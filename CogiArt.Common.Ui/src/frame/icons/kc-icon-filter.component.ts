// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * A funnel (the filter of a list). Painted in the colour of the text around it and decorative, so the control that holds it carries the accessible name.
 */
import { ChangeDetectionStrategy, Component } from '@angular/core';

@Component({
  selector: 'kc-icon-filter',
  styleUrl: './kc-frame-icon.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `<svg
    xmlns="http://www.w3.org/2000/svg"
    viewBox="0 0 24 24"
    width="22"
    height="22"
    aria-hidden="true"
    focusable="false"
  >
    <polygon
      points="22 3 2 3 10 12.46 10 19 14 21 14 12.46 22 3"
      fill="currentColor"
      fill-opacity="0.3"
      stroke="currentColor"
      stroke-width="2"
      stroke-linecap="round"
      stroke-linejoin="round"
    />
  </svg>`,
})
export class KcIconFilterComponent {}
