// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * How the window loads an address in full, and whether that address answers right now.
 */
import { DOCUMENT } from '@angular/common';
import { inject, InjectionToken } from '@angular/core';
import { KcPageLoader } from './kc-page-loader.interface';

export const KC_PAGE_LOADER = new InjectionToken<KcPageLoader>('KC_PAGE_LOADER', {
  providedIn: 'root',
  factory: (): KcPageLoader => {
    const document = inject(DOCUMENT);
    const view = document.defaultView!;
    return {
      origin: view.location.origin,
      baseUri: document.baseURI,
      assign: (url) => view.location.assign(url),
      reachable: (url) =>
        view.fetch(url, { method: 'HEAD', cache: 'no-store' }).then(
          (response) => response.ok,
          () => false,
        ),
    };
  },
});
