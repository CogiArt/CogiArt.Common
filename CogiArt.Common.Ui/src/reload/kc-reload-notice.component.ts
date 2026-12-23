// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The message over the page when a part of the app could not be loaded and the page is not reloaded by itself. It is part of the
 * first bundle of the app, since a later part is exactly what cannot be loaded.
 * @param reason - 'unsaved': reloading would lose something, so it is asked; 'failed': reloading did not help or cannot work now
 * @param canStay - False while no page is on screen yet; then staying is not offered
 * @param reload - The owner wants the page loaded
 * @param stay - The owner closes the message
 */
import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';
import { KcReloadReason } from './kc-reload-reason.type';

@Component({
  selector: 'kc-reload-notice',
  templateUrl: './kc-reload-notice.component.html',
  styleUrl: './kc-reload-notice.component.scss',
  imports: [TranslateModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcReloadNoticeComponent {
  readonly reason = input.required<KcReloadReason>();
  readonly canStay = input(true);
  readonly reload = output<void>();
  readonly stay = output<void>();
}
