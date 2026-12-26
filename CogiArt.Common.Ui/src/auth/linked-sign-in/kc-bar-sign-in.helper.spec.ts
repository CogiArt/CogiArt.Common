// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { Injector, runInInjectionContext, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { of } from 'rxjs';
import { kcBarSignIn } from './kc-bar-sign-in.helper';
import { KcBarSignIn } from './kc-bar-sign-in.interface';
import {
  answerStart,
  configureLinkedSignIn,
  FINISH_URL,
  LinkedSignInContext,
  LinkedSignInShell,
  post,
  RELEASE,
  SILENT_ADDRESS,
  signInAddresses,
  START_URL,
  tickShell,
  VISIBLE_ADDRESS,
} from './linked-sign-in.testing';

const SIGNED_OUT_DONE = '/__shell/signed-out?done=7';

describe('kcBarSignIn', () => {
  let context: LinkedSignInContext;
  let bar: KcBarSignIn;
  const signedOut = signal(false);
  const host = { signedOut: () => signedOut(), ownSignIn: vi.fn(), signedIn: vi.fn() };
  const signOut = { endSession: vi.fn(() => of(undefined)), showSignedOut: vi.fn(() => signedOut.set(true)) };

  const create = async (isSignedOut: boolean, shell?: LinkedSignInShell): Promise<void> => {
    context = configureLinkedSignIn(shell);
    signedOut.set(isSignedOut);
    bar = runInInjectionContext(TestBed.inject(Injector), () => kcBarSignIn({ ...host, signOut }));
    TestBed.tick();
    await tickShell();
  };
  const change = async (isSignedOut: boolean): Promise<void> => {
    signedOut.set(isSignedOut);
    TestBed.tick();
    await tickShell();
  };
  const succeed = async (): Promise<void> => {
    await post(context.shell, { type: 'sign-in-result', status: 'done', release: RELEASE });
    context.http.expectOne(FINISH_URL).flush(null, { status: 204, statusText: 'No Content' });
    await tickShell();
  };

  beforeEach(() => {
    vi.useFakeTimers();
    vi.clearAllMocks();
  });
  afterEach(() => {
    context.http.verify();
    vi.useRealTimers();
    TestBed.resetTestingModule();
  });

  it('asks silently once when the bar finds itself signed out and reports the session', async () => {
    await create(true);
    await answerStart(context.http);
    expect(signInAddresses(context.shell)).toEqual([SILENT_ADDRESS]);

    await succeed();

    expect(host.signedIn).toHaveBeenCalledTimes(1);
    expect(host.ownSignIn).not.toHaveBeenCalled();
  });

  it('asks nothing while there is a session', async () => {
    await create(false);

    bar.retry();
    await tickShell();

    context.http.expectNone(START_URL);
  });

  it('stays quiet after a signed-out answer until the next occasion, which then signs in', async () => {
    await create(true);
    await answerStart(context.http);
    await post(context.shell, { type: 'sign-in-result', status: 'signed-out' });
    await vi.advanceTimersByTimeAsync(600_000);
    context.http.expectNone(START_URL);
    expect(host.signedIn).not.toHaveBeenCalled();

    bar.retry();
    bar.retry();
    await answerStart(context.http);
    await succeed();

    expect(host.signedIn).toHaveBeenCalled();
  });

  it('asks again on an occasion after an earlier session ended', async () => {
    await create(true);
    await answerStart(context.http);
    await succeed();
    await change(false);
    await change(true);
    context.http.expectNone(START_URL);

    bar.retry();
    await answerStart(context.http);
    await succeed();

    expect(host.signedIn).toHaveBeenCalledTimes(2);
  });

  it('confirms a sign-out of the whole client and does not ask by itself afterwards', async () => {
    await create(false);

    await post(context.shell, { type: 'signed-out', ref: '7' });
    TestBed.tick();
    await tickShell();

    expect(signOut.endSession).toHaveBeenCalledTimes(1);
    expect(signInAddresses(context.shell)).toEqual([SIGNED_OUT_DONE]);
    context.http.expectNone(START_URL);
    expect(host.ownSignIn).not.toHaveBeenCalled();
  });

  it('signs in visibly on the click', async () => {
    await create(true);
    await answerStart(context.http);
    await post(context.shell, { type: 'sign-in-result', status: 'signed-out' });

    bar.signIn();
    await answerStart(context.http);
    expect(signInAddresses(context.shell)).toEqual([SILENT_ADDRESS, VISIBLE_ADDRESS]);
    await succeed();

    expect(host.signedIn).toHaveBeenCalledTimes(1);
    expect(host.ownSignIn).not.toHaveBeenCalled();
  });

  it("takes the app's own way when the client can not give a session", async () => {
    await create(true);
    await answerStart(context.http);
    await post(context.shell, { type: 'sign-in-result', status: 'signed-out' });

    bar.signIn();
    await answerStart(context.http);
    await post(context.shell, { type: 'sign-in-result', status: 'refused' });

    expect(host.ownSignIn).toHaveBeenCalledTimes(1);
  });

  it.each<[string, LinkedSignInShell]>([
    ['a plain browser', { contract: null }],
    ['a client without signIn', { signIn: false }],
  ])("asks nothing and keeps the app's own way in %s", async (_name, shell) => {
    await create(true, shell);
    bar.retry();
    bar.signIn();
    await tickShell();

    context.http.expectNone(START_URL);
    expect(host.ownSignIn).toHaveBeenCalledTimes(1);
    expect(signInAddresses(context.shell)).toEqual([]);
  });
});
