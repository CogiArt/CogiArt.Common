// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Lets this window take part in the sign-outs of the app's other windows at the same address (KcSignOutWindowsService), under a name made of
 * the app's storage prefix. SessionStateService.signOut tells the others; a window that hears of an end lets its secret values go at once,
 * asks for no silent sign-in and passes nothing on. Everything else waits for the server, for the word may be older than a new sign-in:
 * with the person signed in nothing more happens, otherwise, also when the state cannot be read in time, the window counts as signed out.
 * When another window tells of a new sign-in, every window reads the state again and nothing else.
 * A window whose bar or text window shows a sign-out itself (KcShellSignOutService.start) leaves that to it. Call it once per
 * window in an injection context, where the app follows its session state; an app that does not call it is not touched.
 */
import { inject } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { filter, switchMap, tap } from 'rxjs';
import { KcSessionEndService } from '../../core';
import { KC_STORAGE_PREFIX } from '../../core/kc-tokens';
import { SessionStateService } from '../shared/session-state.service';
import { KcLinkedSignInService } from './kc-linked-sign-in.service';
import { KcSignOutWindowsService } from './kc-sign-out-windows.service';

const CHANNEL_SUFFIX = 'sign-out';

export function kcFollowSignOutWindows(): void {
  const windows = inject(KcSignOutWindowsService);
  const session = inject(SessionStateService);
  const sessionEnd = inject(KcSessionEndService);
  const linked = inject(KcLinkedSignInService);
  windows.open(inject(KC_STORAGE_PREFIX) + CHANNEL_SUFFIX);
  windows.signedIn
    .pipe(
      switchMap(() => session.load()),
      takeUntilDestroyed(),
    )
    .subscribe();
  windows.ended
    .pipe(
      filter(() => !windows.shownByHost),
      tap(() => {
        sessionEnd.leave();
        linked.signOutStarted();
      }),
      switchMap(() => session.endedElsewhere()),
      takeUntilDestroyed(),
    )
    .subscribe((state) => {
      linked.signOutEnded();
      if (state?.state === 'SignedIn') linked.signedIn();
    });
}
