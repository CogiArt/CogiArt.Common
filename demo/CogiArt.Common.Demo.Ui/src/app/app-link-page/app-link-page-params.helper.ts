// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Reads the query string of the demo page address into the settings of the app link page.
 * @param search - The query string of the address, with or without the leading question mark
 */
import { KcBarRole } from '@cogiart/common/bar';
import {
  APP_LINK_PAGE,
  APP_LINK_PAGE_CODE_ON,
  APP_LINK_PAGE_CODE_PARAM,
  APP_LINK_PAGE_DEFAULT_STATE,
  APP_LINK_PAGE_DEFAULT_THEME,
  APP_LINK_PAGE_PAGE_PARAM,
  APP_LINK_PAGE_ROLE_PARAM,
  APP_LINK_PAGE_STATE_PARAM,
  APP_LINK_PAGE_STATES,
  APP_LINK_PAGE_THEME_PARAM,
  APP_LINK_PAGE_THEMES,
} from './app-link-page.constants';
import { AppLinkPageParams } from './app-link-page-params.interface';

export function parseAppLinkPageParams(search: string): AppLinkPageParams {
  const query = new URLSearchParams(search);
  return {
    active: query.get(APP_LINK_PAGE_PAGE_PARAM) === APP_LINK_PAGE,
    theme: APP_LINK_PAGE_THEMES.find((theme) => theme === query.get(APP_LINK_PAGE_THEME_PARAM)) ?? APP_LINK_PAGE_DEFAULT_THEME,
    state: APP_LINK_PAGE_STATES.find((state) => state === query.get(APP_LINK_PAGE_STATE_PARAM)) ?? APP_LINK_PAGE_DEFAULT_STATE,
    code: query.get(APP_LINK_PAGE_CODE_PARAM) === APP_LINK_PAGE_CODE_ON,
    role: Object.values(KcBarRole).find((role) => role === query.get(APP_LINK_PAGE_ROLE_PARAM)) ?? null,
  };
}
