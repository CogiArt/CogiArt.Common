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
import { configureLinkedSignIn, LinkedSignInContext, LinkedSignInShell, post, signInAddresses, START_URL, tickShell } from './linked-sign-in.testing';

const SIGNED_OUT_ADDRESS = '/__shell/signed-out';
const state = (name: string): SessionState => ({ state: name }) as SessionState;
const failure = (status: number): Observable<never> => throwError(() => new HttpErrorResponse({ status }));

describe('the sign-out button of a page inside the client', () => {
  let context: LinkedSignInContext;
  let session: SessionStateService;
  let linked: KcLinkedSignInService;
  let logout: () => Observable<void>;
  let after: () => Observable<SessionState>;
  let names: (string | undefined)[];

  const create = async (shell: LinkedSignInShell = {}): Promise<void> => {
    logout = () => of(undefined);
    after = () => of(state('SignedIn'));
    names = [];
    const api = { signOut: () => logout(), state: () => after() };
    context = configureLinkedSignIn(shell, [{ provide: DataAuthService, useValue: api }]);
    session = TestBed.inject(SessionStateService);
    linked = TestBed.inject(KcLinkedSignInService);
    session.load().subscribe();
    after = () => of(state('SignedOut'));
    await tickShell();
  };
  const signOut = (): void => void session.signOut().subscribe((answer) => names.push(answer?.state));
  const told = (): string[] => signInAddresses(context.shell);
  const asksSilently = async (): Promise<boolean> => {
    void linked.open();
    void linked.afterUnauthorized();
    await tickShell();
    return context.http.match(START_URL).length > 0;
  };

  beforeEach(() => vi.useFakeTimers());
  afterEach(() => {
    vi.useRealTimers();
    TestBed.resetTestingModule();
  });

  it('asks for no silent sign-in from the click on, nor on the sign-in page that follows', async () => {
    await create();
    const answer = new Subject<void>();
    logout = () => answer;
    signOut();
    expect(await asksSilently()).toBe(false);

    answer.next();
    answer.complete();
    await tickShell();
    expect(names).toEqual(['SignedOut']);
    expect(await asksSilently()).toBe(false);
  });

  it('signs in again when the person asks for it', async () => {
    await create();
    signOut();
    await tickShell();
    void linked.signIn();
    await tickShell();

    expect(context.http.match(START_URL).length).toBe(1);
  });

  it('may ask silently again once the person has signed in with the own password', async () => {
    await create();
    signOut();
    await tickShell();
    after = () => of(state('SignedIn'));
    session.load().subscribe();

    void linked.afterUnauthorized();
    await tickShell();
    expect(context.http.match(START_URL).length).toBe(1);
  });

  it.each([
    ['ended the session', () => of(undefined)],
    ['had none any more', () => failure(401)],
  ])('tells the client nothing when the server %s, for the client would pass it on to a bar that loads after the next sign-in', async (_name, end) => {
    await create();
    logout = end;
    signOut();
    expect([session.state()?.state, names]).toEqual(['SignedOut', ['SignedOut']]);
    await tickShell();

    expect(told()).toEqual([]);
  });

  it('asks for no silent sign-in on focus either, for the client does not know of the sign-out', async () => {
    await create();
    signOut();
    await tickShell();
    void linked.retryQuietly();
    await tickShell();

    expect(context.http.match(START_URL).length).toBe(0);
  });

  it.each([500, 0])('tells the client nothing and asks only by the button when the sign-out failed with %s', async (status) => {
    await create();
    logout = () => failure(status);
    after = () => of(state('SignedIn'));
    signOut();
    await tickShell();

    expect(told()).toEqual([]);
    expect(await asksSilently()).toBe(false);
    void linked.signIn();
    await tickShell();
    expect(context.http.match(START_URL).length).toBe(1);
  });

  it('tells the client nothing and stays quiet when the server does not answer, also when it answers late', async () => {
    await create();
    const late = new Subject<void>();
    logout = () => late;
    after = () => NEVER;
    signOut();
    await vi.advanceTimersByTimeAsync(2 * KC_SIGN_OUT_WAIT_MS);
    late.next();
    late.complete();
    await tickShell();

    expect(told()).toEqual([]);
    expect(await asksSilently()).toBe(false);
  });

  it('works the same outside the client', async () => {
    await create({ webview: false });
    signOut();

    expect(names).toEqual(['SignedOut']);
    expect(context.shell.navigations).toEqual([]);
  });

  it('only confirms when the client tells the bar of the same window of a sign-out', async () => {
    await create();
    TestBed.inject(KcShellSignOutService).start({ endSession: () => failure(401), showSignedOut: () => undefined });
    await tickShell();
    signOut();
    await tickShell();
    await post(context.shell, { type: 'signed-out', ref: '7' });

    expect(told()).toEqual([`${SIGNED_OUT_ADDRESS}?done=7`]);
  });
});
