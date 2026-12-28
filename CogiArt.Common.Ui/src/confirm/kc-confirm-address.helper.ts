// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import {
  KC_CONFIRM_ADDRESS,
  KC_CONFIRM_BACK_PARAMETER,
  KC_CONFIRM_BACK_VALUE,
  KC_CONFIRM_HEAD_PARAMETER,
  KC_CONFIRM_HEAD_VALUE,
  KC_CONFIRM_RETURN_PARAMETER,
  KC_CONFIRM_VALUE,
  KC_CONFIRM_WHOLE_PARAMETER,
  KC_CONFIRM_WHOLE_VALUE,
} from './kc-confirm.constants';

const VALUE = KC_CONFIRM_VALUE.source.slice(1, -1);
const KC_CONFIRM_RETURN_ADDRESS = new RegExp(
  `^${KC_CONFIRM_ADDRESS}\\?(?:ref=${VALUE}(?:&${KC_CONFIRM_WHOLE_PARAMETER}=${KC_CONFIRM_WHOLE_VALUE})?|id=${VALUE}&ref=${VALUE}&window=1(?:&${KC_CONFIRM_HEAD_PARAMETER}=${KC_CONFIRM_HEAD_VALUE})?)` +
    `&${KC_CONFIRM_BACK_PARAMETER}=${KC_CONFIRM_BACK_VALUE}$`,
);

/**
 * Reads the address of the confirmation page. The page works only as the top page of its window and at its exact path; anywhere else
 * there is nothing to confirm.
 * @param view - The window of the page
 * @returns ref: what is confirmed, or null when it is missing or malformed; windowId: the request of the client, or null in a browser;
 * ownHead: the client asked for the page's own head, by head=1 given once in the address of its window
 */
export function kcConfirmAddress(view: Window | null): { ref: string | null; windowId: string | null; ownHead: boolean } {
  if (view === null || view.top !== view || view.location.pathname !== KC_CONFIRM_ADDRESS) return { ref: null, windowId: null, ownHead: false };
  const query = new URLSearchParams(view.location.search);
  const value = (name: string): string | null => {
    const all = query.getAll(name);
    return all.length === 1 && KC_CONFIRM_VALUE.test(all[0]) ? all[0] : null;
  };
  const windowId = query.get('window') === '1' ? value('id') : null;
  const head = query.getAll(KC_CONFIRM_HEAD_PARAMETER);
  return { ref: value('ref'), windowId, ownHead: windowId !== null && head.length === 1 && head[0] === KC_CONFIRM_HEAD_VALUE };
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
 * The sign-in page with the way back to the same confirmation in the same kind of window; null when this page is none, the app names no
 * sign-in page, or the page already is that way back.
 * @param view - The window of the page
 * @param signInPage - The app's sign-in page (KC_CONFIRM_SIGN_IN_PAGE)
 */
export function kcConfirmSignInAddress(view: Window | null, signInPage: string | null): string | null {
  const { ref, windowId, ownHead } = kcConfirmAddress(view);
  if (view === null || ref === null || signInPage === null || new URLSearchParams(view.location.search).has(KC_CONFIRM_BACK_PARAMETER)) return null;
  const back = `${backBase(view, ref, windowId, ownHead)}&${KC_CONFIRM_BACK_PARAMETER}=${KC_CONFIRM_BACK_VALUE}`;
  return `${signInPage}?${KC_CONFIRM_RETURN_PARAMETER}=${encodeURIComponent(back)}`;
}

/**
 * Whether a return address after sign-in is exactly one that kcConfirmSignInAddress names. An app's check of return addresses takes
 * the confirmation page only so.
 * @param address - The return address, percent-decoded once
 */
export function kcConfirmIsReturnAddress(address: string): boolean {
  return KC_CONFIRM_RETURN_ADDRESS.test(address);
}

function backBase(view: Window, ref: string, windowId: string | null, ownHead: boolean): string {
  const head = ownHead ? `&${KC_CONFIRM_HEAD_PARAMETER}=${KC_CONFIRM_HEAD_VALUE}` : '';
  if (windowId !== null) return `${KC_CONFIRM_ADDRESS}?id=${windowId}&ref=${ref}&window=1${head}`;
  return kcConfirmIsSmallWindow(view) === false ? kcConfirmWholeAddress(ref) : `${KC_CONFIRM_ADDRESS}?ref=${ref}`;
}
