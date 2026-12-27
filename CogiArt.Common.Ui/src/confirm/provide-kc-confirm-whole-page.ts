// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * For an app whose confirmations may ask for an own proof: from the small confirmation window the owner reaches the same page as a
 * whole page of the browser. The page is KC_CONFIRM_ADDRESS at the app's own address; only the reference of the shown confirmation goes
 * along, checked for its form, and the page reads the content anew from the server. The page keeps no tie to the window that opened it, so
 * it counts as a small window by its address, unless the address carries the mark of the whole page.
 * @param signInPage - The app's sign-in page, a path of the app that takes returnUrl; the confirmation page goes there when signed out
 * @param otherWindow - For an app with further small windows of its own: answers the way to the whole page when the window is one of
 * them, null otherwise. Such a window counts as a small one; leave is run like the confirmation window's, past a leave question
 */
import { DOCUMENT } from '@angular/common';
import { inject, Provider } from '@angular/core';
import { KC_OWN_PROOF_SMALL_WINDOW } from '../auth/own-proof/kc-own-proof-small-window.token';
import { KC_OWN_PROOF_WHOLE_PAGE } from '../auth/own-proof/kc-own-proof-whole-page.token';
import { KcOwnProofWholePage } from '../auth/own-proof/kc-own-proof-whole-page.interface';
import { KcKeepPageService } from '../core';
import { kcConfirmAddress, kcConfirmIsSmallWindow, kcConfirmWholeAddress } from './kc-confirm-address.helper';
import { KC_CONFIRM_SIGN_IN_PAGE } from './kc-confirm-sign-in-page.token';
import { KC_SHELL_CONFIRM_END_PATH } from './kc-confirm.constants';

export function provideKcConfirmWholePage(
  signInPage: string,
  otherWindow: (view: Window | null) => KcOwnProofWholePage | null = () => null,
): Provider[] {
  const smallWindow: Provider = {
    provide: KC_OWN_PROOF_SMALL_WINDOW,
    useFactory: (): boolean => {
      const view = inject(DOCUMENT).defaultView;
      if (otherWindow(view) !== null) return true;
      return kcConfirmIsSmallWindow(view) ?? view?.opener != null;
    },
  };
  const wholePage: Provider = {
    provide: KC_OWN_PROOF_WHOLE_PAGE,
    useFactory: (): KcOwnProofWholePage => {
      const view = inject(DOCUMENT).defaultView;
      const keptPage = inject(KcKeepPageService);
      const other = otherWindow(view);
      if (other !== null) return { address: () => other.address(), leave: () => keptPage.run(() => other.leave()) };
      return {
        address: () => {
          const { ref } = kcConfirmAddress(view);
          return ref === null ? null : kcConfirmWholeAddress(ref);
        },
        leave: () => {
          const { windowId } = kcConfirmAddress(view);
          if (windowId === null) view?.close();
          else keptPage.run(() => view?.location.assign(`${KC_SHELL_CONFIRM_END_PATH}?id=${windowId}&status=cancelled`));
        },
      };
    },
  };
  return [smallWindow, wholePage, { provide: KC_CONFIRM_SIGN_IN_PAGE, useValue: signInPage }];
}
