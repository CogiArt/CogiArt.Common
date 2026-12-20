// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The role icon kc-icon-ear (an ear, the role that listens): the owner's own template, created with Gemini; licensed AGPL-3.0-only with the repository. Stroke icon, the paths are unchanged.
 * Its colour is fixed: the stripe token of its role.
 */
import { ChangeDetectionStrategy, Component } from '@angular/core';
import { KcIconBaseDirective } from './kc-icon-base.directive';

@Component({
  selector: 'kc-icon-ear',
  styleUrl: './kc-icon.scss',
  host: { class: 'kc-icon-listen' },
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `<svg
    xmlns="http://www.w3.org/2000/svg"
    aria-hidden="true"
    fill="none"
    stroke="currentColor"
    stroke-linecap="round"
    stroke-linejoin="round"
    [attr.viewBox]="viewBox"
    [attr.stroke-width]="strokeWidth"
  >
    <path d="M6.5 9.5a5.5 5.5 0 0 1 11 0c0 2.5-1.5 3.9-2.6 5.2-.9 1.1-1.3 2.1-1.5 3.2a2.1 2.1 0 0 1-4.1.1" />
    <path d="M10 9.5a2.3 2.3 0 0 1 4.4 1c0 1.3-.9 2.1-1.6 3-.5.7-.8 1.3-.8 2" />
  </svg>`,
})
export class KcIconEarComponent extends KcIconBaseDirective {}
