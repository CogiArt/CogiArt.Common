// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Whether the signed-in session is restricted (opened with a recovery code). The session state of the Auth area sets it, the app frame
 * shows it; an app that uses neither never sees a change. It also takes the kind of the session, by which the texts about a restriction
 * name the right reason (kcSessionKind).
 * @param restricted - True while the session is restricted
 * @param set - Takes over what the server said
 * @param setKind - Takes over how the owner signs in
 */
import { DestroyRef, inject, Injectable, signal } from '@angular/core';
import { KcSessionKindValue } from './kc-session-kind.constants';
import { setKcSessionKind } from './kc-session-kind.state';
import { KcSessionKind } from './kc-session-kind.type';

@Injectable({ providedIn: 'root' })
export class KcSessionRestrictionService {
  private readonly value = signal(false);

  readonly restricted = this.value.asReadonly();

  constructor() {
    inject(DestroyRef).onDestroy(() => setKcSessionKind(KcSessionKindValue.OWN));
  }

  set(restricted: boolean): void {
    this.value.set(restricted);
  }

  setKind(kind: KcSessionKind): void {
    setKcSessionKind(kind);
  }
}
