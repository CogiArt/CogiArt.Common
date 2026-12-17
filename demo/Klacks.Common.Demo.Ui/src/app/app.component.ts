// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Root of the demo: it shows the settings page.
 */
import { ChangeDetectionStrategy, Component } from '@angular/core';
import { SettingsPageComponent } from './settings-page/settings-page.component';

@Component({
  selector: 'demo-root',
  imports: [SettingsPageComponent],
  template: '<demo-settings-page />',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AppComponent {}