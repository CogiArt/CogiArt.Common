// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Settings page of the demo, laid out like the profile page of the sister products: the headline, a section header in capitals
 * with a line below and the library's appearance card (theme and UI language) as a tile. An error text the library reports
 * (load or save of the preferences failed) is shown above the section.
 */
import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';
import { AppearanceCardComponent } from '@klacks/common/appearance';
import { DemoNotifier } from '../demo-notifier';

@Component({
  selector: 'demo-settings-page',
  imports: [TranslateModule, AppearanceCardComponent],
  templateUrl: './settings-page.component.html',
  styleUrl: './settings-page.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SettingsPageComponent {
  protected readonly message = inject(DemoNotifier).message;
}