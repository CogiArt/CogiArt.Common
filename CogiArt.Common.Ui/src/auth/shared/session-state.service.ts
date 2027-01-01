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
 * asked for before it is not taken any more. The next answer decides again. Answers may arrive in another order than they were asked for:
 * one that is older than the last one taken changes nothing, and its caller gets what is known now. signOut also tells the app's other windows, where the app takes
 * part (kcFollowSignOutWindows): with the click that the person leaves, and of the end once the server has confirmed it, however late.
 * A window that was signed out and reads that the person is signed in tells them so too; they read the state again.
 * From the click on signOut asks for no silent sign-in until the person signs in. The browser
 * remembers that, also for documents loaded later and when the sign-out failed, for the server may have ended the session all the same; only a window that was signed out forgets it with a sign-in, for one that still counts as
 * signed in may read an answer from before the end. It does not
 * tell the client shell: the client keeps a sign-out for every app until that app's bar confirms it, and a bar that loads only after the
 * next sign-in would end the new session.
 * endedElsewhere is for a window that hears of an end: it reads the state, and when it cannot be read in time the end it heard of counts.
 * After that end and after markSignedOut too, the next answer that the person is signed in allows the silent sign-in again.
 */
import { inject, Injectable, signal } from '@angular/core';
import { AsyncSubject, catchError, defer, map, Observable, of, switchMap, tap, timeout } from 'rxjs';
import { errorKeyFor, HttpStatus, KcSessionRestrictionService, statusOf } from '../../core';
import { KcKeptSignOutService } from '../../core/session/kc-kept-sign-out.service';
import { KcSessionEndService } from '../../core/session/kc-session-end.service';
import { KcLinkedSignInService } from '../linked-sign-in/kc-linked-sign-in.service';
import { KcSignOutWindowsService } from '../linked-sign-in/kc-sign-out-windows.service';
import { KC_SIGN_OUT_WAIT_MS } from '../linked-sign-in/kc-shell-sign-out.constants';
import { DataAuthService } from './data-auth.service';
import { kcSessionKindOf } from './session-kind.helper';
import { SessionState } from './session-state.interface';
import { SessionStateName } from './session-state-name.type';

@Injectable({ providedIn: 'root' })
export class SessionStateService {
  private readonly api = inject(DataAuthService);
  private readonly restriction = inject(KcSessionRestrictionService);
  private readonly sessionEnd = inject(KcSessionEndService);
  private readonly kept = inject(KcKeptSignOutService);
  private readonly windows = inject(KcSignOutWindowsService);
  private readonly linked = inject(KcLinkedSignInService);
  private readonly current = signal<SessionState | null>(null);
  private readonly error = signal<string | null>(null);
  private lastRead: SessionState | null = null;
  private quiet = false;
  private asked = 0;
  private answered = 0;
  private settled = 0;

  readonly state = this.current.asReadonly();
  readonly errorKey = this.error.asReadonly();

  load(): Observable<SessionState | null> {
    return this.take(this.api.state());
  }

  markSignedOut(): void {
    this.quiet = true;
    this.settle(this.asked);
    const known = this.current();
    if (known === null || known.state === 'SignedOut') return;
    this.end(known);
  }

  signOut(): Observable<SessionState | null> {
    return defer(() => {
      this.sessionEnd.leave();
      this.windows.sayLeaving();
      this.linked.signOutStarted();
      this.kept.keep();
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
        tap(() => {
          this.linked.signOutEnded(refused);
          if (refused) this.linked.signedIn();
          if (!confirmed) return;
          this.settle(since);
          this.kept.keep();
        }),
        switchMap(() => this.readInTime()),
        map((state) => state ?? this.unread(confirmed, since)),
      );
    });
  }

  endedElsewhere(): Observable<SessionState | null> {
    return defer(() => {
      const since = this.asked;
      this.settle(since);
      return this.readInTime().pipe(
        map((state) => (state === null ? this.unread(true, since) : this.current())),
        tap((state) => (this.quiet = state?.state !== 'SignedIn')),
      );
    });
  }

  private readInTime(): Observable<SessionState | null> {
    return this.take(this.api.state().pipe(timeout(KC_SIGN_OUT_WAIT_MS)));
  }

  private unread(confirmed: boolean, since: number): SessionState | null {
    const known = this.current();
    if (this.answered > since || (!confirmed && known?.state === 'SignedOut')) return known;
    if (confirmed && this.lastRead !== null) {
      this.settle(since);
      return this.end(this.lastRead);
    }
    this.current.set(null);
    return null;
  }

  /** An end counts: what was asked for up to this question can no longer make the person signed in. */
  private settle(question: number): void {
    this.settled = Math.max(this.settled, question);
  }

  private overtaken(question: number, name: SessionStateName): boolean {
    return question < this.answered || (question <= this.settled && name === 'SignedIn' && this.current()?.state !== 'SignedIn');
  }

  private end(known: SessionState): SessionState {
    const ended: SessionState = { ...known, state: 'SignedOut' };
    this.current.set(ended);
    this.sessionEnd.end();
    return ended;
  }

  private take(answer: Observable<SessionState>): Observable<SessionState | null> {
    const question = ++this.asked;
    return answer.pipe(
      map((state) => {
        if (this.overtaken(question, state.state)) return this.current();
        if (state.state === 'SignedIn' && this.current()?.state === 'SignedOut') {
          this.windows.saySignedIn();
          this.kept.forget();
          if (this.quiet) this.linked.signedIn();
          this.quiet = false;
        }
        this.current.set(state);
        this.lastRead = state;
        this.answered = question;
        this.error.set(null);
        this.restriction.set(state.recoveryRestricted === true);
        this.restriction.setKind(kcSessionKindOf(state));
        if (state.state === 'SignedOut') this.sessionEnd.end();
        return state;
      }),
      catchError((error: unknown) => {
        if (question < this.answered) return of(this.current());
        this.error.set(errorKeyFor(statusOf(error), {}));
        return of(null);
      }),
    );
  }
}