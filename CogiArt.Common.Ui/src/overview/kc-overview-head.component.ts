// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The head of an overview page: the title of the page, as high as a head with an icon command, so the cards start at the same place in
 * every app whether it has a command there or not.
 * @param heading - The translated title
 */
import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { KcPageTitleComponent } from '../frame/page-title/kc-page-title.component';

@Component({
  selector: 'kc-overview-head',
  imports: [KcPageTitleComponent],
  template: '<kc-page-title [heading]="heading()"><ng-content ngProjectAs="[kcPageTitleCommands]" /></kc-page-title>',
  styleUrl: './kc-overview-head.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcOverviewHeadComponent {
  readonly heading = input.required<string>();
}
