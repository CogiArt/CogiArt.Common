// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The one navigation of app and house through the shell (contract 2, section 9). An app reports its pages and settings sections as data and opens the
 * house for the shared points; the house gets the front app with its pages and leads back to them. Without a house nothing is sent.
 * @param front - In the house: the app in front, the section asked for, that app's pages and its settings sections; null before the shell said it
 * @param report - An app's pages; sent once per document and again when they change
 * @param openHouse - Opens the house at its settings or profile
 * @param openFrontItem - In the house: back to a page of the front app
 */
import { computed, inject, Injectable, signal } from '@angular/core';
import {
  KC_SECTION_OPEN_PAGE_PARAM,
  KC_SECTION_OPEN_PATH,
  KC_SECTION_OPEN_ROLE_PARAM,
  KC_SECTION_OPEN_TOP_PARAM,
  KC_SHELL_HOME,
  KC_SHELL_NAV_ID_PARAM,
  KC_SHELL_NAV_OPEN_PATH,
  kcShellNavAddress,
  KcShellBridgeService,
  KcShellNavItem,
} from '../../core';
import { KcHouseFront } from './kc-house-front.interface';

@Injectable({ providedIn: 'root' })
export class KcHouseNavService {
  private readonly bridge = inject(KcShellBridgeService);
  private reported: string | null = null;

  /** Set by the frame: the shared part of settings and profile is in the house (a house and an app that says sharedInHouse). */
  readonly shared = signal(false);

  readonly front = computed<KcHouseFront | null>(() => {
    const nav = this.bridge.nav();
    if (nav === null) return null;
    const items = nav.items.filter((item) => item.group === undefined);
    return { role: nav.role, page: nav.page, items, sections: nav.items.filter((item) => item.group !== undefined) };
  });

  report(items: readonly KcShellNavItem[]): void {
    const address = kcShellNavAddress(items);
    if (address === null || !this.bridge.hasHouse()) return;
    this.bridge.afterListen(() => {
      if (address === this.reported) return;
      this.reported = address;
      this.bridge.navigate(address);
    });
  }

  openHouse(page: 'settings' | 'profile'): void {
    this.bridge.navigate(
      `${KC_SECTION_OPEN_PATH}?${KC_SECTION_OPEN_ROLE_PARAM}=${KC_SHELL_HOME}&${KC_SECTION_OPEN_PAGE_PARAM}=${page}&${KC_SECTION_OPEN_TOP_PARAM}=0`,
    );
  }

  openFrontItem(id: string): void {
    this.bridge.navigate(`${KC_SHELL_NAV_OPEN_PATH}?${KC_SHELL_NAV_ID_PARAM}=${encodeURIComponent(id)}`);
  }
}
