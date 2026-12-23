// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The symbols a page of an app can name for the house's navigation. A name the house does not know gets the general one.
 */
import { Type } from '@angular/core';
import { KcIconBookOpenComponent } from '../icons/kc-icon-book-open.component';
import { KcIconChatComponent } from '../icons/kc-icon-chat.component';
import { KcIconNotesComponent } from '../icons/kc-icon-notes.component';
import { KcIconRefreshComponent } from '../icons/kc-icon-refresh.component';
import { KcIconSettingComponent } from '../icons/kc-icon-setting.component';
import { KcIconTrayComponent } from '../icons/kc-icon-tray.component';
import { KcIconUserComponent } from '../icons/kc-icon-user.component';

export const KC_NAV_SYMBOLS: Readonly<Record<string, Type<unknown>>> = {
  notes: KcIconNotesComponent,
  tray: KcIconTrayComponent,
  chat: KcIconChatComponent,
  'book-open': KcIconBookOpenComponent,
  refresh: KcIconRefreshComponent,
  settings: KcIconSettingComponent,
  user: KcIconUserComponent,
};

export const KC_NAV_GENERAL_SYMBOL: Type<unknown> = KcIconNotesComponent;
