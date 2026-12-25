// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { KC_CONFIRM_ADDRESS, KC_CONFIRM_VALUE } from './kc-confirm.constants';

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
