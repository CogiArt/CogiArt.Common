// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The session state of the app (root): load asks GET session and keeps the answer in the signal state (null before the first answer
 * or when the API did not answer; then errorKey holds the text). The app shows the setup, the sign-in or its pages by it and calls load
 * again after a sign-in, a sign-out or a 401 of its own calls. signOut lets secret values leave the page at once, ends the session and loads the state again; it always comes to an
 * end: each of the two calls gets a few seconds, the first one stays on its way after that. When the state cannot be read then, the
 * answer to the sign-out decides: confirmed (or a 401, there was no session) the person counts as signed out, otherwise the state is null,
 * for nobody knows whether the session is still there. A confirmation counts until that point; one that comes later changes nothing.
 * What is newer than the sign-out stays: an answer that was asked for after it (after its confirmation, if there is one), and for an
 * unclear sign-out also that the person is signed out already. markSignedOut is for an app that had the session ended by another way and knows
 * that the server confirmed it: the person counts as signed out even when the state cannot be read after it, and an answer that was
 * asked for before it is not taken any more. The next answer decides again. signOut also tells the app's other windows, where the app takes
 * part (kcFollowSignOutWindows): with the click that the person leaves, and of the end once the server has confirmed it, however late.
 * A window that was signed out and reads that the person is signed in tells them so too; they read the state again.
 * Inside the client shell signOut follows KcShellSignOutService: no silent sign-in from the click on until the person signs in, unless
 * the server refused the sign-out, and a confirmed end is signalled to the client once, a moment before the page learns of it.
 * endedElsewhere is for a window that hears of an end: it reads the state, and when it cannot be read in time the end it heard of counts.
 * After that end and after markSignedOut too, the next answer that the person is signed in allows the silent sign-in again.
 */
import { inject, Injectable, signal } from '@angular/core';
import { AsyncSubject, catchError, defer, map, Observable, of, switchMap, tap, timeout, timer } from 'rxjs';
import { errorKeyFor, HttpStatus, KcSessionRestrictionService, KcShellBridgeService, statusOf } from '../../core';
import { KcSessionEndService } from '../../core/session/kc-session-end.service';
import { KC_SHELL_SIGNED_OUT_PATH } from '../../core/shell/kc-shell-bridge.constants';
import { KcLinkedSignInService } from '../linked-sign-in/kc-linked-sign-in.service';
import { KcSignOutWindowsService } from '../linked-sign-in/kc-sign-out-windows.service';
import { KC_SHOW_SIGNED_OUT_DELAY_MS, KC_SIGN_OUT_WAIT_MS } from '../linked-sign-in/kc-shell-sign-out.constants';
import { DataAuthService } from './data-auth.service';
import { kcSessionKindOf } from './session-kind.helper';
import { SessionState } from './session-state.interface';

@Injectable({ providedIn: 'root' })
export class SessionStateService {
  private readonly api = inject(DataAuthService);
  private readonly restriction = inject(KcSessionRestrictionService);
  private readonly sessionEnd = inject(KcSessionEndService);
  private readonly windows = inject(KcSignOutWindowsService);
  private readonly linked = inject(KcLinkedSignInService);
  private readonly bridge = inject(KcShellBridgeService);
  private readonly current = signal<SessionState | null>(null);
  private readonly error = signal<string | null>(null);
  private lastRead: SessionState | null = null;
  private quiet = false;
  private readings = 0;
  private asked = 0;
  private answered = 0;

  readonly state = this.current.asReadonly();
  readonly errorKey = this.error.asReadonly();

  load(): Observable<SessionState | null> {
    return this.take(this.api.state());
  }

  markSignedOut(): void {
    this.quiet = true;
    this.readings++;
    const known = this.current();
    if (known === null || known.state === 'SignedOut') return;
    this.end(known);
  }

  signOut(): Observable<SessionState | null> {
    return defer(() => {
      this.sessionEnd.leave();
      this.windows.sayLeaving();
      this.linked.signOutStarted();
      this.quiet = true;
      const ended = new AsyncSubject<void>();
      let confirmed = false;
      let refused = false;
      let since = this.asked;
      const confirm = (): void => {
        confirmed = true;
        since = this.asked;
        this.windows.sayEnded();
      };
      this.api
        .signOut()
        .pipe(tap({ complete: confirm, error: (error: unknown) => (statusOf(error) === HttpStatus.UNAUTHORIZED ? confirm() : (refused = true)) }))
        .subscribe(ended);
      return ended.pipe(
        timeout(KC_SIGN_OUT_WAIT_MS),
        catchError(() => of(undefined)),
        switchMap(() => this.tellClient(confirmed, refused)),
        switchMap(() => this.readInTime()),
        map((state) => state ?? this.unread(confirmed, since)),
      );
    });
  }

  endedElsewhere(): Observable<SessionState | null> {
    return defer(() => {
      const since = this.asked;
      return this.readInTime().pipe(
        map((state) => (state === null ? this.unread(true, since) : this.current())),
        tap((state) => (this.quiet = state?.state !== 'SignedIn')),
      );
    });
  }

  private tellClient(confirmed: boolean, refused: boolean): Observable<unknown> {
    this.linked.signOutEnded(confirmed || refused);
    if (refused) this.linked.signedIn();
    if (!confirmed || !this.bridge.passesSignIn()) return of(undefined);
    this.bridge.signal(KC_SHELL_SIGNED_OUT_PATH);
    return timer(KC_SHOW_SIGNED_OUT_DELAY_MS);
  }

  private readInTime(): Observable<SessionState | null> {
    return this.take(this.api.state().pipe(timeout(KC_SIGN_OUT_WAIT_MS)));
  }

  private unread(confirmed: boolean, since: number): SessionState | null {
    const known = this.current();
    if (this.answered > since || (!confirmed && known?.state === 'SignedOut')) return known;
    if (confirmed && this.lastRead !== null) {
      this.readings++;
      return this.end(this.lastRead);
    }
    this.current.set(null);
    return null;
  }

  private end(known: SessionState): SessionState {
    const ended: SessionState = { ...known, state: 'SignedOut' };
    this.current.set(ended);
    this.sessionEnd.end();
    return ended;
  }

  private take(answer: Observable<SessionState>): Observable<SessionState | null> {
    const reading = this.readings;
    const question = ++this.asked;
    return answer.pipe(
      tap((state) => {
        if (reading !== this.readings) return;
        if (state.state === 'SignedIn' && this.current()?.state === 'SignedOut') {
          this.windows.saySignedIn();
          if (this.quiet) this.linked.signedIn();
          this.quiet = false;
        }
        this.current.set(state);
        this.lastRead = state;
        this.answered = Math.max(this.answered, question);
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