// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The one navigation of app and house through the shell (contract 2, section 9). An app reports its pages as data and opens the
 * house for the shared points; the house gets the front app with its pages and leads back to them. Without a house nothing is sent.
 * @param front - In the house: the app in front, the section asked for and that app's pages; null before the shell said it
 * @param report - An app's pages; sent once per document and again when they change
 * @param openHouse - Opens the house at its settings or profile
 * @param openFrontItem - In the house: back to a page of the front app
 */
import { inject, Injectable, signal } from '@angular/core';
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
  KcShellMessageType,
  KcShellNavItem,
} from '../../core';
import { KcHouseFront } from './kc-house-front.interface';

@Injectable({ providedIn: 'root' })
export class KcHouseNavService {
  private readonly bridge = inject(KcShellBridgeService);
  private readonly frontValue = signal<KcHouseFront | null>(null);
  private reported: string | null = null;

  readonly front = this.frontValue.asReadonly();

  constructor() {
    this.bridge.onMessage((message) => {
      if (message.type !== KcShellMessageType.NAV) return;
      const { role, page, items } = message;
      this.frontValue.set({ role, page, items });
    });
  }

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
