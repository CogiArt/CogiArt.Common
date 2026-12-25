// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * A row of cards of an overview page: as many columns as fit, one on a phone. The small cards with one figure are at least 200px
 * wide, the wide ones with a chart or a list at least 460px.
 * @param wide - True for the row of wide cards
 */
import { booleanAttribute, ChangeDetectionStrategy, Component, input } from '@angular/core';

@Component({
  selector: 'kc-overview-grid',
  template: '<ng-content />',
  styleUrl: './kc-overview-grid.component.scss',
  host: { '[class.wide]': 'wide()' },
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcOverviewGridComponent {
  readonly wide = input(false, { transform: booleanAttribute });
}
