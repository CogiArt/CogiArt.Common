// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The one navigation of app and house (contract 2, section 9): the addresses and the limits of a report of pages.
 */
export const KC_SHELL_NAV_PATH = '/__shell/nav';
export const KC_SHELL_NAV_OPEN_PATH = '/__shell/nav-open';
export const KC_SHELL_NAV_ID_PARAM = 'id';
export const KC_SHELL_NAV_NAME_PATTERN = /^[a-z0-9][a-z0-9-]{0,39}$/;
export const KC_SHELL_NAV_LABEL_MAX = 80;
export const KC_SHELL_NAV_ITEMS_MAX = 12;
export const KC_SHELL_NAV_ADDRESS_MAX = 32000;
export const KC_SHELL_NAV_SETTINGS_GROUP = 'settings';
export const KC_SHELL_READY_PATH = '/bar/__ready?contract=1';
