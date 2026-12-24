// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Whether the signed-in session is restricted (opened with a recovery code). The session state of the Auth area sets it, the app frame
 * shows it; an app that uses neither never sees a change.
 * @param restricted - True while the session is restricted
 * @param set - Takes over what the server said
 */
import { Injectable, signal } from '@angular/core';

@Injectable({ providedIn: 'root' })
export class KcSessionRestrictionService {
  private readonly value = signal(false);

  readonly restricted = this.value.asReadonly();

  set(restricted: boolean): void {
    this.value.set(restricted);
  }
}
