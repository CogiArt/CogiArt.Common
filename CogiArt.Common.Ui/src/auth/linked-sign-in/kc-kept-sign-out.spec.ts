// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { NEVER, Observable, of, Subject, throwError } from 'rxjs';
import { DataAuthService } from '../shared/data-auth.service';
import { SessionState } from '../shared/session-state.interface';
import { SessionStateService } from '../shared/session-state.service';
import { KcLinkedSignInService } from './kc-linked-sign-in.service';
import { KC_SIGN_OUT_WAIT_MS } from './kc-shell-sign-out.constants';
import { KcShellSignOutService } from './kc-shell-sign-out.service';
import { answerStart, configureLinkedSignIn, FINISH_URL, LinkedSignInContext, post, RELEASE, START_URL, tickShell } from './linked-sign-in.testing';

const KEY = 'test.signed-out-by-person';
const state = (name: string): SessionState => ({ state: name }) as SessionState;
const failure = (status: number): Observable<never> => throwError(() => new HttpErrorResponse({ status }));

describe('a sign-out on the page that later documents remember', () => {
  let context: LinkedSignInContext;
  let session: SessionStateService;
  let linked: KcLinkedSignInService;
  let logout: () => Observable<void>;
  let read: () => Observable<SessionState>;

  /** A new document of the app: nothing is left but what the browser keeps. */
  const open = (): void => {
    TestBed.resetTestingModule();
    const api = { signOut: () => logout(), state: () => read() };
    context = configureLinkedSignIn({}, [{ provide: DataAuthService, useValue: api }]);
    session = TestBed.inject(SessionStateService);
    linked = TestBed.inject(KcLinkedSignInService);
  };
  const reads = (name: string): void => {
    read = () => of(state(name));
    session.load().subscribe();
  };
  const kept = (): boolean => localStorage.getItem(KEY) !== null;
  const asks = async (ask: () => unknown): Promise<number> => {
    void ask();
    await tickShell();
    return context.http.match(START_URL).length;
  };
  const silent: [string, () => unknown][] = [
    ['open', () => linked.open()],
    ['afterUnauthorized', () => linked.afterUnauthorized()],
    ['retryQuietly', () => (linked.useOwnPassword(), linked.open(), linked.signOutStarted(), linked.signOutEnded(), linked.retryQuietly())],
  ];

  beforeEach(() => {
    vi.useFakeTimers();
    logout = () => of(undefined);
    read = () => of(state('SignedIn'));
    open();
    session.load().subscribe();
  });
  afterEach(() => {
    vi.useRealTimers();
    vi.unstubAllGlobals();
    TestBed.resetTestingModule();
  });

  it.each(silent)('asks for no silent sign-in by %s in a document loaded after it', async (_name, ask) => {
    read = () => of(state('SignedOut'));
    session.signOut().subscribe();
    open();

    expect(await asks(ask)).toBe(0);
  });

  it.each(silent)('asks by %s in a new document as before when nobody signed out', async (_name, ask) => {
    open();

    expect(await asks(ask)).toBe(1);
  });

  it('is remembered with the click, before the server has answered, and keeps only that', () => {
    logout = () => NEVER;
    session.signOut().subscribe();

    expect(Object.keys(localStorage)).toEqual([KEY]);
    expect(localStorage.getItem(KEY)).toBe('1');
  });

  it('is forgotten when the person asks for the sign-in, and the button always works', async () => {
    session.signOut().subscribe();
    open();

    expect(await asks(() => linked.signIn())).toBe(1);
    expect(kept()).toBe(false);
  });

  it('is forgotten when a new document reads signed out and then a sign-in of its own', () => {
    read = () => of(state('SignedOut'));
    session.signOut().subscribe();
    open();
    reads('SignedOut');
    expect(kept()).toBe(true);
    reads('SignedIn');

    expect(kept()).toBe(false);
  });

  it('stays when another window that is signed in still reads signed in after the click', () => {
    localStorage.setItem(KEY, '1');
    reads('SignedIn');

    expect(kept()).toBe(true);
  });

  it('stays when a document loaded between the click and the end reads signed in', () => {
    localStorage.setItem(KEY, '1');
    open();
    reads('SignedIn');

    expect(kept()).toBe(true);
  });

  it.each([0, 500, 502, 504])('stays when the sign-out fails with %s, for the server may have ended the session all the same', async (status) => {
    logout = () => failure(status);
    read = () => of(state('SignedOut'));
    session.signOut().subscribe();
    expect(kept()).toBe(true);
    open();

    expect(await asks(() => linked.open())).toBe(0);
  });

  it('stays when the failure comes after the wait', async () => {
    const late = new Subject<void>();
    logout = () => late;
    session.signOut().subscribe();
    await vi.advanceTimersByTimeAsync(2 * KC_SIGN_OUT_WAIT_MS);
    late.error(new HttpErrorResponse({ status: 504 }));

    expect(kept()).toBe(true);
  });

  it('stays when a first click fails after a second one was confirmed', async () => {
    const first = new Subject<void>();
    logout = () => first;
    session.signOut().subscribe();
    await vi.advanceTimersByTimeAsync(2 * KC_SIGN_OUT_WAIT_MS);
    logout = () => of(undefined);
    read = () => of(state('SignedOut'));
    session.signOut().subscribe();
    first.error(new HttpErrorResponse({ status: 0 }));

    expect(kept()).toBe(true);
  });

  it('is set again with a confirmation in time, in case another window read a sign-in from before the end', () => {
    const confirmation = new Subject<void>();
    logout = () => confirmation;
    session.signOut().subscribe();
    localStorage.removeItem(KEY);
    confirmation.next();
    confirmation.complete();

    expect(kept()).toBe(true);
  });

  it('is not set again by a confirmation after the wait, for the person may have signed in since', async () => {
    const confirmation = new Subject<void>();
    logout = () => confirmation;
    session.signOut().subscribe();
    await vi.advanceTimersByTimeAsync(2 * KC_SIGN_OUT_WAIT_MS);
    localStorage.removeItem(KEY);
    confirmation.next();
    confirmation.complete();

    expect(kept()).toBe(false);
  });

  it('stays when there was no session any more', () => {
    logout = () => failure(401);
    read = () => of(state('SignedOut'));
    session.signOut().subscribe();

    expect(kept()).toBe(true);
  });

  it('is not remembered for an end the client shares or a sign-out of the bar', async () => {
    const signOut = TestBed.inject(KcShellSignOutService);
    signOut.start({ endSession: () => of(undefined), showSignedOut: () => session.markSignedOut() });
    await post(context.shell, { type: 'signed-out', ref: '3' });
    await signOut.signOut();

    expect(kept()).toBe(false);
  });

  it('stops a silent attempt another window began before the click, before it opens a session', async () => {
    const attempt = linked.afterUnauthorized();
    await answerStart(context.http);
    localStorage.setItem(KEY, '1');
    await post(context.shell, { type: 'sign-in-result', status: 'done', release: RELEASE });

    context.http.expectNone(FINISH_URL);
    expect(await attempt).toBe(false);
  });

  it('works as before without an error when the browser keeps nothing', async () => {
    const refuse = (): never => {
      throw new DOMException('blocked', 'SecurityError');
    };
    vi.stubGlobal('localStorage', { getItem: refuse, setItem: refuse, removeItem: refuse, clear: () => undefined });
    read = () => of(state('SignedOut'));
    session.signOut().subscribe();
    expect(await asks(() => linked.afterUnauthorized())).toBe(0);
    open();

    expect(await asks(() => linked.open())).toBe(1);
  });
});
