// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Lets a component drop secret values as soon as the session has ended, also when one arrives after that: the page may stay on screen
 * while the sign-in page still loads or cannot be loaded. Call it in an injection context. It watches SessionStateService.state, so it
 * also works with a session service of the app's own. Ended means signed out or a set-up is needed. When the state becomes unknown after it
 * was known, which only a sign-out without an answer leaves behind, it drops once: the session may still live, so what comes after that
 * stays. A state that merely could not be read again keeps its old value and drops nothing.
 * It is not for values that are valid already and shown only once, nor for a page where nobody is signed in yet.
 * @param holds - True while there is something to drop; reads signals
 * @param forget - Drops it, so that holds is false afterwards
 */
import { effect, inject, untracked } from '@angular/core';
import { SessionStateName } from './session-state-name.type';
import { SessionStateService } from './session-state.service';

export function kcForgetOnSessionEnd(holds: () => boolean, forget: () => void): void {
  const session = inject(SessionStateService);
  let before: SessionStateName | undefined;
  effect(() => {
    const name = session.state()?.state;
    const ended = name === undefined ? before !== undefined : name !== 'SignedIn';
    before = name;
    if (ended && holds()) untracked(forget);
  });
}
