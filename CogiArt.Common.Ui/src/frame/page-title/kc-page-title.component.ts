// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The title of a page: its one level-1 heading, with the page's commands (usually icon commands) at the far end of the same row.
 * @param heading - The translated title
 * @param headingId - Id of the heading, for aria-labelledby of the page; empty sets none
 * @param kcPageTitleCommands - Projected commands, marked with this attribute
 */
import { ChangeDetectionStrategy, Component, input } from '@angular/core';

@Component({
  selector: 'kc-page-title',
  templateUrl: './kc-page-title.component.html',
  styleUrl: './kc-page-title.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcPageTitleComponent {
  readonly heading = input.required<string>();
  readonly headingId = input('');
}
