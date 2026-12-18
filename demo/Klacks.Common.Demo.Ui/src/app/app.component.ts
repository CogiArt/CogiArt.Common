// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Root of the demo: it loads the session state of the library's Auth area and shows the setup card (no owner yet), the sign-in card
 * (signed out) or the settings page with a sign-out button (signed in); a load that failed shows its text and a retry.
 */
import { ChangeDetectionStrategy, Component, inject, OnInit } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';
import { KcSetupCardComponent, KcSignInCardComponent, SessionStateService } from '@klacks/common/auth';
import { SettingsPageComponent } from './settings-page/settings-page.component';

@Component({
  selector: 'demo-root',
  imports: [TranslateModule, SettingsPageComponent, KcSetupCardComponent, KcSignInCardComponent],
  templateUrl: './app.component.html',
  styleUrl: './app.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AppComponent implements OnInit {
  protected readonly session = inject(SessionStateService);

  ngOnInit(): void {
    this.reload();
  }

  protected reload(): void {
    this.session.load().subscribe();
  }

  protected signOut(): void {
    this.session.signOut().subscribe();
  }
}