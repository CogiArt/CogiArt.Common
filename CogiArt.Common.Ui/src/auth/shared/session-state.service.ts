// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The session state of the app (root): load asks GET session and keeps the answer in the signal state (null before the first answer
 * or when the API did not answer; then errorKey holds the text). The app shows the setup, the sign-in or its pages by it and calls load
 * again after a sign-in, a sign-out or a 401 of its own calls. signOut ends the session and loads the state again.
 */
import { inject, Injectable, signal } from '@angular/core';
import { catchError, Observable, of, switchMap, tap } from 'rxjs';
import { errorKeyFor, KcSessionRestrictionService, statusOf } from '../../core';
import { KcSessionEndService } from '../../core/session/kc-session-end.service';
import { DataAuthService } from './data-auth.service';
import { kcSessionKindOf } from './session-kind.helper';
import { SessionState } from './session-state.interface';

@Injectable({ providedIn: 'root' })
export class SessionStateService {
  private readonly api = inject(DataAuthService);
  private readonly restriction = inject(KcSessionRestrictionService);
  private readonly sessionEnd = inject(KcSessionEndService);
  private readonly current = signal<SessionState | null>(null);
  private readonly error = signal<string | null>(null);

  readonly state = this.current.asReadonly();
  readonly errorKey = this.error.asReadonly();

  load(): Observable<SessionState | null> {
    return this.api.state().pipe(
      tap((state) => {
        this.current.set(state);
        this.error.set(null);
        this.restriction.set(state.recoveryRestricted === true);
        this.restriction.setKind(kcSessionKindOf(state));
        if (state.state === 'SignedOut') this.sessionEnd.end();
      }),
      catchError((error: unknown) => {
        this.error.set(errorKeyFor(statusOf(error), {}));
        return of(null);
      }),
    );
  }

  signOut(): Observable<SessionState | null> {
    return this.api.signOut().pipe(
      catchError(() => of(undefined)),
      switchMap(() => this.load()),
    );
  }
}