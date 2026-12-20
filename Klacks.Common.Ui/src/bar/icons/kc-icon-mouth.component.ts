// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The role icon kc-icon-mouth (a mouth, the role that writes): the owner's own template, created with Gemini; licensed AGPL-3.0-only with the repository. Stroke icon, the paths are unchanged.
 * @param selected - Draws the icon in the selection colour instead of the standard colour
 */
import { ChangeDetectionStrategy, Component } from '@angular/core';
import { KcIconBaseDirective } from './kc-icon-base.directive';

@Component({
  selector: 'kc-icon-mouth',
  styleUrl: './kc-icon.scss',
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
    <path d="M3.5 12.2c2.2-1.8 4.2-3.1 6.1-2.5.8.2 1.6.7 2.4.7s1.6-.5 2.4-.7c1.9-.6 3.9.7 6.1 2.5" />
    <path d="M3.5 12.2c2.6 3.3 5.4 5 8.5 5s5.9-1.7 8.5-5" />
    <path d="M5.5 12.3c2.2.8 4.3 1.1 6.5 1.1s4.3-.3 6.5-1.1" />
  </svg>`,
})
export class KcIconMouthComponent extends KcIconBaseDirective {}
