// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The outline of the one settings page: the points of all apps and, below, the sections of the app in focus. Used by the house and
 * by an app's own settings page; it only shows and reports clicks.
 * @param common - The points of all apps
 * @param appName - Heading of the second group
 * @param sections - The sections of the app in focus; none hides the second group
 * @param commonSelected - Click on a point of all apps, with its id
 * @param sectionSelected - Click on a section of the app, with its id
 */
import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';
import { KcSettingsOutlineEntry } from './kc-settings-outline-entry.interface';

@Component({
  selector: 'kc-settings-outline',
  imports: [TranslateModule],
  templateUrl: './kc-settings-outline.component.html',
  styleUrl: './kc-settings-outline.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcSettingsOutlineComponent {
  readonly common = input.required<readonly KcSettingsOutlineEntry[]>();
  readonly appName = input('');
  readonly sections = input<readonly KcSettingsOutlineEntry[]>([]);
  readonly commonSelected = output<string>();
  readonly sectionSelected = output<string>();
}
