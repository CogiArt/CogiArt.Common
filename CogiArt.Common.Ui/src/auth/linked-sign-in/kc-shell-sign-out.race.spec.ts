// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { TestBed } from '@angular/core/testing';
import { Subject } from 'rxjs';
import { KcShellBridgeService } from '../../core';
import { KcLinkedSignInService } from './kc-linked-sign-in.service';
import { KcShellSignOutService } from './kc-shell-sign-out.service';
import { KcSignInAnswerService } from './kc-sign-in-answer.service';
import {
  answerStart,
  APPROVE_URL,
  configureLinkedSignIn,
  FINISH_URL,
  LinkedSignInContext,
  post,
  RELEASE,
  REQUEST,
  SILENT_ADDRESS,
  signInAddresses,
  START_URL,
  tickShell,
} from './linked-sign-in.testing';

const SIGNED_OUT = '/__shell/signed-out';
const DONE = `${SIGNED_OUT}?done=r1`;

describe('a sign-out beats a running sign-in', () => {
  let context: LinkedSignInContext;
  let linked: KcLinkedSignInService;
  let signOut: KcShellSignOutService;
  let logout: Subject<void>;
  let ended: number;
  let shown: number;

  const startSignOut = async (): Promise<void> => {
    signOut.start({
      endSession: () => {
        ended++;
        return logout;
      },
      showSignedOut: () => shown++,
    });
    await tickShell();
  };
  const logoutDone = async (): Promise<void> => {
    logout.next();
    logout.complete();
    await tickShell();
  };
  const signedOutByShell = (): Promise<void> => post(context.shell, { type: 'signed-out', ref: 'r1' });
  const untilFinish = async (): Promise<void> => {
    await answerStart(context.http);
    await post(context.shell, { type: 'sign-in-result', status: 'done', release: RELEASE });
  };

  beforeEach(() => {
    vi.useFakeTimers();
    context = configureLinkedSignIn();
    linked = TestBed.inject(KcLinkedSignInService);
    signOut = TestBed.inject(KcShellSignOutService);
    logout = new Subject<void>();
    ended = 0;
    shown = 0;
  });
  afterEach(() => {
    context.http.verify();
    vi.useRealTimers();
    TestBed.resetTestingModule();
  });

  it('aborts a running start, ends the session and only then confirms', async () => {
    await startSignOut();
    const attempt = linked.open();
    const start = context.http.expectOne(START_URL);

    await signedOutByShell();

    expect(start.cancelled).toBe(true);
    expect(ended).toBe(1);
    expect(signInAddresses(context.shell)).toEqual([]);
    await logoutDone();
    expect(signInAddresses(context.shell)).toEqual([DONE]);
    expect(await attempt).toBe(false);
  });

  it('aborts a finish that has not answered yet', async () => {
    await startSignOut();
    const attempt = linked.open();
    await untilFinish();
    const finish = context.http.expectOne(FINISH_URL);

    await signedOutByShell();

    expect(finish.cancelled).toBe(true);
    expect(ended).toBe(1);
    await logoutDone();
    expect(signInAddresses(context.shell)).toEqual([SILENT_ADDRESS, DONE]);
    expect(await attempt).toBe(false);
    expect(linked.phase()).toBe('needs-person');
  });

  it('ends the session of a finish that answered before the sign-out', async () => {
    await startSignOut();
    const attempt = linked.open();
    await untilFinish();
    context.http.expectOne(FINISH_URL).flush(null, { status: 204, statusText: 'x' });
    await tickShell();
    expect(await attempt).toBe(true);

    await signedOutByShell();
    await logoutDone();

    expect(ended).toBe(1);
    expect(signInAddresses(context.shell)).toEqual([SILENT_ADDRESS, DONE]);
    expect(linked.phase()).toBe('needs-person');
  });

  it.each(['start', 'finish'])('aborts a running %s on the own sign-out too, before it reports it', async (running) => {
    await startSignOut();
    void linked.open();
    if (running === 'finish') await untilFinish();
    const call = context.http.expectOne(running === 'start' ? START_URL : FINISH_URL);

    const done = signOut.signOut();

    expect(call.cancelled).toBe(true);
    await logoutDone();
    expect(await done).toBe(true);
    expect(context.shell.navigations.at(-1)).toBe(SIGNED_OUT);
  });

  it('starts no attempt while the session is being ended, and allows one after it', async () => {
    await startSignOut();
    await signedOutByShell();

    expect(await linked.signIn()).toBe(false);
    void linked.open();
    void linked.afterUnauthorized();
    void linked.retryQuietly();
    context.http.expectNone(START_URL);

    await logoutDone();
    void linked.signIn();
    context.http.expectOne(START_URL);
  });

  it('allows the button again when ending the session failed', async () => {
    await startSignOut();
    await signedOutByShell();
    logout.error(new Error('unreachable'));
    await tickShell();

    void linked.signIn();

    context.http.expectOne(START_URL);
    expect(signInAddresses(context.shell)).toEqual([]);
  });

  it('aborts at once also when the app has not started the sign-out service yet', async () => {
    void linked.open();
    await untilFinish();
    const finish = context.http.expectOne(FINISH_URL);
    TestBed.inject(KcShellBridgeService).start();

    await signedOutByShell();

    expect(finish.cancelled).toBe(true);
    expect(await linked.signIn()).toBe(false);
    context.http.expectNone(START_URL);
    await startSignOut();
    await logoutDone();
    expect(ended).toBe(1);
    expect(signInAddresses(context.shell)).toEqual([SILENT_ADDRESS, DONE]);
  });

  describe('on the answering side', () => {
    const approving = async (): Promise<ReturnType<LinkedSignInContext['http']['expectOne']>> => {
      TestBed.inject(KcSignInAnswerService).start();
      await tickShell();
      await post(context.shell, { type: 'sign-in-request', ref: '7', from: 'write', mode: 'silent', request: REQUEST });
      return context.http.expectOne(APPROVE_URL);
    };

    it('aborts a running approve on signed-out and answers nothing of it', async () => {
      await startSignOut();
      const approve = await approving();

      await signedOutByShell();
      await logoutDone();

      expect(approve.cancelled).toBe(true);
      expect(signInAddresses(context.shell)).toEqual([DONE]);
    });

    it('does the same without a sign-out service', async () => {
      const approve = await approving();

      await signedOutByShell();

      expect(approve.cancelled).toBe(true);
      expect(signInAddresses(context.shell)).toEqual([]);
    });

    it('aborts a running approve on the own sign-out too', async () => {
      await startSignOut();
      const approve = await approving();

      const done = signOut.signOut();

      expect(approve.cancelled).toBe(true);
      await logoutDone();
      await done;
      expect(signInAddresses(context.shell)).toEqual([SIGNED_OUT]);
    });
  });
});
