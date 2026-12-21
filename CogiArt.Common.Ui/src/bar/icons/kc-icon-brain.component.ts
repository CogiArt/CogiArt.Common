// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The role icon kc-icon-brain (a brain, the role that conducts): the owner's own template, created with Gemini; licensed AGPL-3.0-only with the repository. Stroke icon, the paths are unchanged.
 * Its colour is fixed: the stripe token of its role.
 */
import { ChangeDetectionStrategy, Component } from '@angular/core';
import { KcIconBaseDirective } from './kc-icon-base.directive';

@Component({
  selector: 'kc-icon-brain',
  styleUrl: './kc-icon.scss',
  host: { class: 'kc-icon-conduct' },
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
    <path d="M12 5.5a3.5 3.5 0 0 0-6.5 1.8A3.3 3.3 0 0 0 4 12.5a3.4 3.4 0 0 0 1.4 5.6A3.5 3.5 0 0 0 12 19.5" />
    <path d="M12 5.5a3.5 3.5 0 0 1 6.5 1.8 3.3 3.3 0 0 1 1.5 5.2 3.4 3.4 0 0 1-1.4 5.6A3.5 3.5 0 0 1 12 19.5" />
    <path d="M12 5.5v14" />
    <path d="M8.5 9.5c1 0 1.8.6 2.2 1.4" />
    <path d="M15.5 9.5c-1 0-1.8.6-2.2 1.4" />
    <path d="M7.5 14.5h2.7" />
    <path d="M13.8 14.5h2.7" />
  </svg>`,
})
export class KcIconBrainComponent extends KcIconBaseDirective {}
