// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The notice an app places at the root of its bar and text window: once a sign-out has ended the session it says that unsaved input is still
 * on the page, and its button shows the app as signed out. Nothing is shown otherwise.
 */
import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';
import { KcShellSignOutService } from './kc-shell-sign-out.service';

@Component({
  selector: 'kc-signed-out-notice',
  imports: [TranslateModule],
  templateUrl: './kc-signed-out-notice.component.html',
  styleUrl: './kc-signed-out-notice.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcSignedOutNoticeComponent {
  protected readonly signOut = inject(KcShellSignOutService);
}
