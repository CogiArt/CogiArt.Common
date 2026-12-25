// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The head of an overview page: the title of the page with the reload command at the far end, as high as a head with an icon command,
 * so the cards start at the same place in every app. The command shows once the app names it; while the page reads it spins and takes
 * no further click. Its symbol is the two arrows of a pass, as on the overview the other apps are made after.
 * @param heading - The translated title
 * @param reloadLabel - Translated name of the reload command; empty shows none
 * @param busy - True while the page reads
 * @param reload - The owner asked to read the page again
 */
import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { COMMAND_ICONS } from '../core/icon-command/command-icons.constants';
import { KcIconCommandDirective } from '../core/icon-command/kc-icon-command.directive';
import { KcIconRefreshComponent } from '../frame/icons/kc-icon-refresh.component';
import { KcPageTitleComponent } from '../frame/page-title/kc-page-title.component';

@Component({
  selector: 'kc-overview-head',
  imports: [FaIconComponent, KcIconCommandDirective, KcIconRefreshComponent, KcPageTitleComponent],
  templateUrl: './kc-overview-head.component.html',
  styleUrl: './kc-overview-head.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcOverviewHeadComponent {
  readonly heading = input.required<string>();
  readonly reloadLabel = input('');
  readonly busy = input(false);
  readonly reload = output<void>();

  protected readonly spinnerIcon = COMMAND_ICONS.spinner;
}