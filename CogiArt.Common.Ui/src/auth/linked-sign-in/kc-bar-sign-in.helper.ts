// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * How the input bar of an app signs in inside the client, whose bar has a session of its own: one silent attempt when the bar
 * finds itself without a session, one each time retry is called, the visible sign-in on the person's click. Without a client
 * that passes the sign-in on nothing is asked and the click keeps the app's own way. Call it in the injection context of the
 * bar page, never of the chat panel.
 * @param host - The bar's session: whether it is signed out, its own way to the sign-in, what follows a success, and the session
 *   to end when the whole client signs out (without it the client keeps refusing silent attempts)
 */
import { DestroyRef, effect, inject, untracked } from '@angular/core';
import { KcBarSignInHost } from './kc-bar-sign-in-host.interface';
import { KcBarSignIn } from './kc-bar-sign-in.interface';
import { KcLinkedSignInService } from './kc-linked-sign-in.service';
import { KcShellSignOutService } from './kc-shell-sign-out.service';
import { KcSignInPhase } from './kc-sign-in-phase.constants';
import { KcSignInPhaseName } from './kc-sign-in-phase.type';

const OWN_WAY_PHASES: ReadonlySet<KcSignInPhaseName> = new Set([KcSignInPhase.OWN_SIGN_IN, KcSignInPhase.SOURCE_UNREACHABLE]);

export function kcBarSignIn(host: KcBarSignInHost): KcBarSignIn {
  const linked = inject(KcLinkedSignInService);
  const destroyRef = inject(DestroyRef);
  if (host.signOut !== undefined) destroyRef.onDestroy(inject(KcShellSignOutService).start(host.signOut));

  const follow = (attempt: Promise<boolean>): Promise<boolean> =>
    attempt.then((signedIn) => {
      if (signedIn && !destroyRef.destroyed) host.signedIn?.();
      return signedIn;
    });
  const asks = (): boolean => linked.takesPart() && host.signedOut();

  effect(() => {
    if (!host.signedOut()) return;
    untracked(() => {
      if (linked.takesPart()) void follow(linked.open());
    });
  });

  return {
    retry: () => {
      if (!asks()) return;
      // open covers a page that never asked or whose earlier sign-in ended; a running attempt is shared, so this stays one.
      void linked.open();
      void follow(linked.retryQuietly());
    },
    signIn: () => {
      if (!linked.takesPart()) {
        host.ownSignIn();
        return;
      }
      void follow(linked.signIn()).then((signedIn) => {
        if (!signedIn && !destroyRef.destroyed && OWN_WAY_PHASES.has(linked.phase())) host.ownSignIn();
      });
    },
  };
}
