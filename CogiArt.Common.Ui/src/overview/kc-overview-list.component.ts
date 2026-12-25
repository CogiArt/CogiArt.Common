// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The list of a wide overview card: one row per entry, each row a link to its item.
 * @param rows - The entries, already translated and formatted
 */
import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { faChevronRight } from '@fortawesome/free-solid-svg-icons';
import { KcOverviewRow } from './kc-overview-row.interface';

@Component({
  selector: 'kc-overview-list',
  imports: [FaIconComponent, RouterLink],
  templateUrl: './kc-overview-list.component.html',
  styleUrl: './kc-overview-list.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcOverviewListComponent {
  readonly rows = input.required<readonly KcOverviewRow[]>();

  protected readonly openIcon = faChevronRight;
}
