// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The session state of the app (root): load asks GET session and keeps the answer in the signal state (null before the first answer
 * or when the API did not answer; then errorKey holds the text). The app shows the setup, the sign-in or its pages by it and calls load
 * again after a sign-in, a sign-out or a 401 of its own calls. signOut lets secret values leave the page at once, ends the session and loads the state again; it always comes to an
 * end: each of the two calls gets a few seconds, the first one stays on its way after that. When the state cannot be read then, it is
 * null: nobody knows whether the session is still there. markSignedOut is for an app that had the session ended by another way and knows
 * that the server confirmed it: the person counts as signed out even when the state cannot be read after it, and an answer that was
 * asked for before it is not taken any more. The next answer decides again.
 */
import { inject, Injectable, signal } from '@angular/core';
import { AsyncSubject, catchError, defer, Observable, of, switchMap, tap, timeout } from 'rxjs';
import { errorKeyFor, KcSessionRestrictionService, statusOf } from '../../core';
import { KcSessionEndService } from '../../core/session/kc-session-end.service';
import { KC_SIGN_OUT_WAIT_MS } from '../linked-sign-in/kc-shell-sign-out.constants';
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
  private readings = 0;

  readonly state = this.current.asReadonly();
  readonly errorKey = this.error.asReadonly();

  load(): Observable<SessionState | null> {
    return this.take(this.api.state());
  }

  markSignedOut(): void {
    this.readings++;
    const known = this.current();
    if (known === null || known.state === 'SignedOut') return;
    this.current.set({ ...known, state: 'SignedOut' });
    this.sessionEnd.end();
  }

  signOut(): Observable<SessionState | null> {
    return defer(() => {
      this.sessionEnd.leave();
      const ended = new AsyncSubject<void>();
      this.api.signOut().subscribe(ended);
      return ended.pipe(
        timeout(KC_SIGN_OUT_WAIT_MS),
        catchError(() => of(undefined)),
        switchMap(() => this.take(this.api.state().pipe(timeout(KC_SIGN_OUT_WAIT_MS)))),
        tap((state) => {
          if (state === null) this.current.set(null);
        }),
      );
    });
  }

  private take(answer: Observable<SessionState>): Observable<SessionState | null> {
    const reading = this.readings;
    return answer.pipe(
      tap((state) => {
        if (reading !== this.readings) return;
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
}