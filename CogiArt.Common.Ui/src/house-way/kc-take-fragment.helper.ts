// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Reads the fragment of the address once and removes it, from the address at once and from the router's state as soon as no
 * navigation is running (else the router writes it back with its next one). Call it when the page's component is created or later,
 * never before the router has begun the navigation to the page (no app initializer), and before any wait.
 * @param view - The window
 * @param router - The app's router
 * @returns The fragment without the #, empty when there is none
 */
import { NavigationCancel, NavigationCancellationCode, NavigationEnd, NavigationError, Router } from '@angular/router';
import { filter, take } from 'rxjs';

export function kcTakeFragment(view: Window, router: Router): string {
  if (view.location.hash === '') return '';
  const fragment = view.location.hash.slice(1);
  view.history.replaceState(view.history.state, '', view.location.href.split('#')[0]);
  const forget = (): void => {
    const target = router.parseUrl(router.url);
    target.fragment = null;
    void router.navigateByUrl(target, { replaceUrl: true });
  };
  if (router.currentNavigation() === null) {
    forget();
    return fragment;
  }
  router.events
    .pipe(
      filter(
        (event) =>
          event instanceof NavigationEnd ||
          event instanceof NavigationError ||
          (event instanceof NavigationCancel && event.code !== NavigationCancellationCode.SupersededByNewNavigation),
      ),
      take(1),
    )
    .subscribe(forget);
  return fragment;
}
