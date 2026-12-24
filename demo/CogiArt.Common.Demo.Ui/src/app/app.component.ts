// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Root of the demo: it loads the session state of the library's Auth area and shows the setup card (no owner yet), the sign-in card
 * (signed out) or the settings page with a sign-out button (signed in); a load that failed shows its text and a retry. Each time the
 * owner is signed in, the server preferences load again (the first load at start may have met a 401). The address ?page=bar-gallery shows only the bar gallery page (no session, no server call); it is the page of the screenshot gate npm run bar-gallery. ?page=frame shows only the
 * app frame page the same way; it is the page of npm run frame-gallery. ?page=app-link shows only the two AppLink cards with fake data, ?page=sections only the section outline with a stand-in host.
 * ?page=house-bar is the hidden page of a house: it starts answering the client with a session and leaves its address without one.
 * The path /from-house is the return page of the sign-in at the house, /allow the stand-in of the house's page, /sensitive a step that needs the proof there (npm run house-way-walk).
 */
import { ChangeDetectionStrategy, Component, computed, effect, inject, OnInit } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router, RouterOutlet } from '@angular/router';
import { TranslateModule } from '@ngx-translate/core';
import { filter, map } from 'rxjs';
import { PreferenceSyncService } from '@cogiart/common/appearance';
import { KcHouseBarComponent, KcSetupCardComponent, KcSignInCardComponent, SessionStateService } from '@cogiart/common/auth';
import { KC_HOUSE_PAGE_PATH, KC_HOUSE_RETURN_PATH } from '@cogiart/common/house-way';
import { AppLinkPageComponent } from './app-link-page/app-link-page.component';
import { parseAppLinkPageParams } from './app-link-page/app-link-page-params.helper';
import { BarGalleryComponent } from './bar-gallery/bar-gallery.component';
import { parseBarGalleryParams } from './bar-gallery/bar-gallery-params.helper';
import { FramePageComponent } from './frame-page/frame-page.component';
import { parseFramePageParams } from './frame-page/frame-page-params.helper';
import { SectionsPageComponent } from './sections-page/sections-page.component';
import { parseSectionsPageParams } from './sections-page/sections-page-params.helper';
import { SettingsPageComponent } from './settings-page/settings-page.component';
import { DEMO_HOUSE_BAR_PAGE, DEMO_PAGE_PARAM, DEMO_SIGNED_OUT_PATH } from './demo.constants';

@Component({
  selector: 'demo-root',
  imports: [TranslateModule, AppLinkPageComponent, BarGalleryComponent, FramePageComponent, SectionsPageComponent, SettingsPageComponent, KcHouseBarComponent, KcSetupCardComponent, KcSignInCardComponent, RouterOutlet],
  templateUrl: './app.component.html',
  styleUrl: './app.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AppComponent implements OnInit {
  protected readonly gallery = parseBarGalleryParams(globalThis.location.search);
  protected readonly frame = parseFramePageParams(globalThis.location.search);
  protected readonly appLink = parseAppLinkPageParams(globalThis.location.search);
  protected readonly sections = parseSectionsPageParams(globalThis.location.search);
  protected readonly houseBar = new URLSearchParams(globalThis.location.search).get(DEMO_PAGE_PARAM) === DEMO_HOUSE_BAR_PAGE;
  protected readonly signedOutPath = DEMO_SIGNED_OUT_PATH;
  protected readonly session = inject(SessionStateService);
  protected readonly houseSession = computed(() => (this.session.state() === null ? null : this.signedIn()));
  protected readonly housePath = KC_HOUSE_PAGE_PATH;
  protected readonly returnPath = KC_HOUSE_RETURN_PATH;
  protected readonly sensitivePath = '/sensitive';
  protected readonly path = toSignal(
    inject(Router).events.pipe(
      filter((event) => event instanceof NavigationEnd),
      map((event) => event.urlAfterRedirects.split(/[?#]/)[0]),
    ),
    { initialValue: globalThis.location.pathname },
  );
  private readonly preferences = inject(PreferenceSyncService);
  private readonly signedIn = computed(() => this.session.state()?.state === 'SignedIn');

  constructor() {
    effect(() => {
      if (this.signedIn()) this.preferences.load();
    });
  }

  ngOnInit(): void {
    if (!this.gallery.active && !this.frame.active && !this.appLink.active && !this.sections.active) this.reload();
  }

  protected reload(): void {
    this.session.load().subscribe();
  }

  protected signOut(): void {
    this.session.signOut().subscribe();
  }
}