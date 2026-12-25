// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * One card of an overview page: its level-2 heading, which leads to the page behind it, a line, and the content. While the data is
 * loading or after it failed, the card says so in place of the content; a failure has a retry command.
 * @param heading - The translated title
 * @param headingLink - Where the title leads
 * @param headingFragment - Fragment of that address, if any
 * @param headingQuery - Query parameters of that address, if any
 * @param headingIcon - Symbol before the title, as on the wide cards
 * @param loading - True while the data is under way
 * @param loadingKey - Translation key of the loading line
 * @param errorKey - Translation key of what failed, or null
 * @param retryKey - Translation key of the retry command
 * @param retry - The owner asked to load again
 */
import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { Params, RouterLink } from '@angular/router';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { faMagnifyingGlass, IconDefinition } from '@fortawesome/free-solid-svg-icons';
import { TranslateModule } from '@ngx-translate/core';

let nextId = 0;

@Component({
  selector: 'kc-overview-tile',
  imports: [FaIconComponent, RouterLink, TranslateModule],
  templateUrl: './kc-overview-tile.component.html',
  styleUrl: './kc-overview-tile.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcOverviewTileComponent {
  readonly heading = input.required<string>();
  readonly headingLink = input.required<string>();
  readonly headingFragment = input<string>();
  readonly headingQuery = input<Params>();
  readonly headingIcon = input<IconDefinition | null>(null);
  readonly loading = input(false);
  readonly loadingKey = input('');
  readonly errorKey = input<string | null>(null);
  readonly retryKey = input('');
  readonly retry = output<void>();

  protected readonly headingId = `kc-overview-tile-${nextId++}`;
  protected readonly retryIcon = faMagnifyingGlass;
}
