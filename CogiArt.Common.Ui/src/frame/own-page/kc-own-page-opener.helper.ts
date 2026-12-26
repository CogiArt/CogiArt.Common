// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Opens a page of the app at its own address in a window of its own: inside a frame what cannot be done there is done on that
 * page. Without a known address nothing happens. Call in an injection context.
 * @param page - The page to open
 */
import { DOCUMENT, inject } from '@angular/core';
import { safeWebAddress } from '../../core/web-address/safe-web-address.helper';
import { KC_FRAME_OUTSIDE } from '../outside/kc-frame-outside.token';

export function kcOwnPageOpener(page = '/settings'): () => void {
  const outside = inject(KC_FRAME_OUTSIDE, { optional: true });
  const view = inject(DOCUMENT).defaultView;
  return () => {
    const origin = safeWebAddress(outside?.ownAddress ?? null);
    if (origin !== null) view?.open(origin + page, '_blank', 'noopener');
  };
}
