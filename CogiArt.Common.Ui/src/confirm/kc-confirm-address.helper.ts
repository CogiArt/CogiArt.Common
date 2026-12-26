// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { KC_CONFIRM_ADDRESS, KC_CONFIRM_RETURN_PARAMETER, KC_CONFIRM_VALUE, KC_CONFIRM_WHOLE_PARAMETER, KC_CONFIRM_WHOLE_VALUE } from './kc-confirm.constants';

/**
 * Reads the address of the confirmation page. The page works only as the top page of its window and at its exact path; anywhere else
 * there is nothing to confirm.
 * @param view - The window of the page
 * @returns ref: what is confirmed, or null when it is missing or malformed; windowId: the request of the client, or null in a browser
 */
export function kcConfirmAddress(view: Window | null): { ref: string | null; windowId: string | null } {
  if (view === null || view.top !== view || view.location.pathname !== KC_CONFIRM_ADDRESS) return { ref: null, windowId: null };
  const query = new URLSearchParams(view.location.search);
  const value = (name: string): string | null => {
    const all = query.getAll(name);
    return all.length === 1 && KC_CONFIRM_VALUE.test(all[0]) ? all[0] : null;
  };
  return { ref: value('ref'), windowId: query.get('window') === '1' ? value('id') : null };
}

/**
 * Whether the confirmation page is a small window: always, unless its address carries the mark of the whole page. Null on any other page.
 * @param view - The window of the page
 */
export function kcConfirmIsSmallWindow(view: Window | null): boolean | null {
  if (view?.location.pathname !== KC_CONFIRM_ADDRESS) return null;
  return new URLSearchParams(view.location.search).get(KC_CONFIRM_WHOLE_PARAMETER) !== KC_CONFIRM_WHOLE_VALUE;
}

/**
 * The whole page of one confirmation.
 * @param ref - The reference kcConfirmAddress read
 */
export function kcConfirmWholeAddress(ref: string): string {
  return `${KC_CONFIRM_ADDRESS}?ref=${ref}&${KC_CONFIRM_WHOLE_PARAMETER}=${KC_CONFIRM_WHOLE_VALUE}`;
}

/**
 * The sign-in page with the way back to the whole page of the same confirmation; null when this page is none or the app names no sign-in page.
 * @param view - The window of the page
 * @param signInPage - The app's sign-in page (KC_CONFIRM_SIGN_IN_PAGE)
 */
export function kcConfirmSignInAddress(view: Window | null, signInPage: string | null): string | null {
  const { ref } = kcConfirmAddress(view);
  if (ref === null || signInPage === null || kcConfirmIsSmallWindow(view) !== false) return null;
  return `${signInPage}?${KC_CONFIRM_RETURN_PARAMETER}=${encodeURIComponent(kcConfirmWholeAddress(ref))}`;
}
