// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { Observable, of, throwError } from 'rxjs';
import { KcShellBridgeService, KcUnsavedInputService } from '../../core';
import { KcLinkedSignInService } from './kc-linked-sign-in.service';
import { KcShellSignOutService } from './kc-shell-sign-out.service';
import { configureLinkedSignIn, LinkedSignInContext, LinkedSignInShell, LISTEN, post, signInAddresses, START_URL, tickShell } from './linked-sign-in.testing';

const SIGNED_OUT = '/__shell/signed-out';
const failure = (status: number): Observable<never> => throwError(() => new HttpErrorResponse({ status }));

describe('KcShellSignOutService', () => {
  let context: LinkedSignInContext;
  let service: KcShellSignOutService;
  let session: () => Observable<unknown>;
  let ended: number;
  let shown: number;

  const create = async (shell?: LinkedSignInShell): Promise<void> => {
    context = configureLinkedSignIn(shell);
    service = TestBed.inject(KcShellSignOutService);
    session = () => of(undefined);
    ended = 0;
    shown = 0;
    service.start({
      endSession: () => {
        ended++;
        return session();
      },
      showSignedOut: () => shown++,
    });
    await tickShell();
  };

  beforeEach(() => vi.useFakeTimers());
  afterEach(() => {
    context.http.verify();
    vi.useRealTimers();
    TestBed.resetTestingModule();
  });

  it('listens, ends the own session first and then reports the sign-out', async () => {
    await create();
    expect(context.shell.navigations).toEqual([LISTEN]);

    expect(await service.signOut()).toBe(true);

    expect([ended, shown]).toEqual([1, 1]);
    expect(signInAddresses(context.shell)).toEqual([SIGNED_OUT]);
  });

  it('reports nothing when the server could not be reached', async () => {
    await create();
    session = () => failure(0);

    expect(await service.signOut()).toBe(false);

    expect(shown).toBe(0);
    expect(signInAddresses(context.shell)).toEqual([]);
  });

  it('keeps the page after its own sign-out too while input is unsaved', async () => {
    await create();
    TestBed.inject(KcUnsavedInputService).register({ input: () => true });

    expect(await service.signOut()).toBe(true);

    expect(signInAddresses(context.shell)).toEqual([SIGNED_OUT]);
    expect(service.holding()).toBe(true);
    expect(shown).toBe(0);
  });

  it('asks nothing silently after its own sign-out', async () => {
    await create();
    await service.signOut();

    await TestBed.inject(KcLinkedSignInService).afterUnauthorized();

    context.http.expectNone(START_URL);
  });

  it.each<[string, LinkedSignInShell]>([
    ['a plain browser', { contract: null }],
    ['a shell without signIn', { signIn: false }],
  ])('signs out without any shell address in %s', async (_name, shell) => {
    await create(shell);

    expect(await service.signOut()).toBe(true);

    expect(shown).toBe(1);
    expect(context.shell.navigations).toEqual([]);
  });

  it.each([
    ['a session', () => of(undefined)],
    ['no session', () => failure(401)],
  ])('follows a sign-out elsewhere with %s and confirms it', async (_name, end) => {
    await create();
    session = end;

    await post(context.shell, { type: 'signed-out', ref: '12' });

    expect(shown).toBe(1);
    expect(signInAddresses(context.shell)).toEqual([`${SIGNED_OUT}?done=12`]);
  });

  it('only confirms when the shell tells the app that signed out itself, so there is no loop', async () => {
    await create();
    await service.signOut();
    session = () => failure(401);

    await post(context.shell, { type: 'signed-out', ref: 'k9Qx' });
    await post(context.shell, { type: 'signed-out', ref: 'm2Zr' });

    expect(signInAddresses(context.shell)).toEqual([SIGNED_OUT, `${SIGNED_OUT}?done=k9Qx`, `${SIGNED_OUT}?done=m2Zr`]);
  });

  it('returns a random ref unchanged', async () => {
    await create();

    await post(context.shell, { type: 'signed-out', ref: 'Zq+9/x=_-7f' });

    const [address] = signInAddresses(context.shell);
    expect(new URL(address, 'http://127.0.0.1').searchParams.get('done')).toBe('Zq+9/x=_-7f');
  });

  it('follows a sign-out that came before the app had started the service', async () => {
    context = configureLinkedSignIn();
    service = TestBed.inject(KcShellSignOutService);
    TestBed.inject(KcShellBridgeService).start();
    await tickShell();
    await post(context.shell, { type: 'signed-out', ref: 'early' });

    service.start({ endSession: () => of(undefined), showSignedOut: () => undefined });
    await tickShell();

    expect(signInAddresses(context.shell)).toEqual([`${SIGNED_OUT}?done=early`]);
  });

  it.each([0, 500])('does not confirm when ending the session fails with %s', async (status) => {
    await create();
    session = () => failure(status);

    await post(context.shell, { type: 'signed-out', ref: '12' });

    expect(shown).toBe(0);
    expect(service.holding()).toBe(false);
    expect(signInAddresses(context.shell)).toEqual([]);
  });

  it('confirms but keeps the page while input is unsaved, without asking the browser question', async () => {
    await create();
    TestBed.inject(KcUnsavedInputService).register({ input: () => true });
    TestBed.tick();

    await post(context.shell, { type: 'signed-out', ref: '12' });

    expect(signInAddresses(context.shell)).toEqual([`${SIGNED_OUT}?done=12`]);
    expect(context.shell.asked).toEqual([]);
    expect(service.holding()).toBe(true);
    expect(shown).toBe(0);

    service.release();
    service.release();
    expect(service.holding()).toBe(false);
    expect(shown).toBe(1);
  });
});
