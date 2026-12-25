// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The fixed values of the switcher.
 * @param KC_APPS_ROUTE - The route of the app's own server, below its API base
 * @param KC_HOUSE_APPS_ROUTE - The route of the house that names its own connected apps; only a full session of the owner may ask it
 * @param KC_HOUSE_ROLE - The role that stands for the house
 * @param KC_SWITCH_START_PATH - Where another app opens
 * @param KC_SWITCH_SETTINGS_PATH - Where it opens from the settings, and where the house always opens
 * @param KC_MIN_APPS_TO_SWITCH - The own app counts, the house does not
 */
export const KC_APPS_ROUTE = '/app-link/sign-in/apps';
export const KC_HOUSE_APPS_ROUTE = '/app-link/clients/apps';
export const KC_HOUSE_ROLE = 'house';
export const KC_SWITCH_START_PATH = '/';
export const KC_SWITCH_SETTINGS_PATH = '/settings';
export const KC_MIN_APPS_TO_SWITCH = 2;
export const KC_UNNAMED_APP_LETTER = '?';
