// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The address a start leads to, or null for anything but the house page with a request of the allowed form.
 * @param start - The answer of the app's server
 */
import { isSignInRequest } from '../core/shell/kc-shell-sign-in-value.helper';
import { parseKcHouseOrigin } from '../house-way/kc-house-origin.helper';
import { KC_HOUSE_PAGE_PATH } from '../house-way/kc-house.constants';
import { KcHouseStart } from './kc-house-start.interface';

export function kcHouseStartAddress({ housePage, request }: KcHouseStart): string | null {
  if (housePage === undefined || !housePage.endsWith(KC_HOUSE_PAGE_PATH) || !isSignInRequest(request)) return null;
  return parseKcHouseOrigin(housePage.slice(0, -KC_HOUSE_PAGE_PATH.length)) === null ? null : `${housePage}#${request}`;
}
