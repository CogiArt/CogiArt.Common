// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Fixed values of the section outline: the order of the app sections, the form of a section's address and the reserved shell
 * address that opens the section of another app.
 */
import { KcShellRoleName, KcShellRoleNames } from '../../core';
import { KC_FRAME_FIXED_PAGE } from '../kc-frame.constants';
import { KcSectionPage } from './kc-section-page.type';

export const KC_SECTION_ALL_APPS = 'all';
export const KC_SECTION_SETTINGS_PAGE: KcSectionPage = 'settings';
export const KC_SECTION_ROLE_ORDER: readonly KcShellRoleName[] = [KcShellRoleNames.LISTEN, KcShellRoleNames.WRITE, KcShellRoleNames.CONDUCT];
export const KC_SECTION_ID_PREFIX = 'kc-section-';
export const KC_SECTION_OPEN_PATH = '/__shell/open';
export const KC_SECTION_OPEN_ROLE_PARAM = 'role';
export const KC_SECTION_OPEN_PAGE_PARAM = 'page';
export const KC_SECTION_OPEN_TOP_PARAM = 'top';
export const KC_SECTION_UNAVAILABLE = 'unavailable';
export const KC_SECTION_DEFAULT_PATHS: Readonly<Record<KcSectionPage, string>> = {
  settings: KC_FRAME_FIXED_PAGE.SETTINGS.path,
  profile: KC_FRAME_FIXED_PAGE.PROFILE.path,
};
