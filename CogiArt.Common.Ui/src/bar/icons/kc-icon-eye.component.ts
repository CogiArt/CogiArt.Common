// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The role icon kc-icon-eye (an eye, the role that researches): an own stroke drawing, an almond outline with a round iris.
 * Its colour is fixed: the stripe token of its role.
 */
import { ChangeDetectionStrategy, Component } from '@angular/core';
import { KcIconBaseDirective } from './kc-icon-base.directive';

@Component({
  selector: 'kc-icon-eye',
  styleUrl: './kc-icon.scss',
  host: { class: 'kc-icon-research' },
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
    <path d="M3 12c2.3-4.1 5.3-6.2 9-6.2s6.7 2.1 9 6.2c-2.3 4.1-5.3 6.2-9 6.2S5.3 16.1 3 12z" />
    <path d="M8.8 12a3.2 3.2 0 1 0 6.4 0 3.2 3.2 0 1 0-6.4 0" />
  </svg>`,
})
export class KcIconEyeComponent extends KcIconBaseDirective {}
