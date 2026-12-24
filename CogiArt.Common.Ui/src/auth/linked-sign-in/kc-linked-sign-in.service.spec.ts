// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { TestBed } from '@angular/core/testing';
import { KC_BACKGROUND_REQUEST } from '../../core';
import { KcLinkedSignInService } from './kc-linked-sign-in.service';
import {
  answerStart,
  configureLinkedSignIn,
  FINISH_URL,
  LinkedSignInContext,
  LinkedSignInShell,
  LISTEN,
  post,
  RELEASE,
  SILENT_ADDRESS,
  signInAddresses,
  START_URL,
  tickShell,
  VISIBLE_ADDRESS,
  ATTEMPT,
} from './linked-sign-in.testing';

describe('KcLinkedSignInService', () => {
  let context: LinkedSignInContext;
  let service: KcLinkedSignInService;

  const create = (shell?: LinkedSignInShell): void => {
    context = configureLinkedSignIn(shell);
    service = TestBed.inject(KcLinkedSignInService);
  };
  const succeed = async (): Promise<void> => {
    await post(context.shell, { type: 'sign-in-result', status: 'done', release: RELEASE });
    context.http.expectOne(FINISH_URL).flush(null, { status: 204, statusText: 'No Content' });
    await tickShell();
  };

  beforeEach(() => vi.useFakeTimers());
  afterEach(() => {
    context.http.verify();
    vi.useRealTimers();
    TestBed.resetTestingModule();
  });

  it('asks once, silently: listen first, then the request, then finish with the release value', async () => {
    create();

    const done = service.open();
    const start = context.http.expectOne(START_URL);
    expect(start.request.body).toBeNull();
    start.flush({ attemptId: ATTEMPT, request: 'REQUEST_sentinel~1.a' });
    await tickShell();
    expect(context.shell.navigations).toEqual([LISTEN, SILENT_ADDRESS]);
    expect(service.phase()).toBe('opening');

    await post(context.shell, { type: 'sign-in-result', status: 'done', release: RELEASE });
    const finish = context.http.expectOne(FINISH_URL);
    expect(finish.request.body).toEqual({ attemptId: ATTEMPT, release: RELEASE });
    finish.flush(null, { status: 204, statusText: 'No Content' });

    expect(await done).toBe(true);
    expect(service.phase()).toBe('signed-in');
  });

  it.each<[string, LinkedSignInShell]>([
    ['a plain browser', { contract: null }],
    ['an older shell without signIn', { signIn: false }],
    ['no message channel', { webview: false }],
  ])('asks nothing and loads no shell address in %s', async (_name, shell) => {
    create(shell);

    expect(await service.open()).toBe(false);
    expect(await service.signIn()).toBe(false);
    expect(await service.afterUnauthorized()).toBe(false);
    expect(await service.retryQuietly()).toBe(false);
    await tickShell();

    expect(service.phase()).toBe('own-sign-in');
    expect(context.shell.navigations).toEqual([]);
  });

  const refuse = async (reason: string): Promise<void> => {
    context.http.expectOne(START_URL).flush({ reason }, { status: 409, statusText: 'Conflict' });
    await tickShell();
  };

  it.each<[string, string, string]>([
    ['not-linked', 'own-sign-in', 'own-sign-in'],
    ['no-right', 'own-sign-in', 'own-sign-in'],
    ['unreachable', 'source-unreachable', 'source-unreachable'],
    ['sign-out-pending', 'needs-person', 'source-unreachable'],
    ['something-new', 'own-sign-in', 'own-sign-in'],
  ])('after a start refused with %s stands at %s silently and at %s after a click', async (reason, silent, visible) => {
    create();
    const first = service.open();
    await refuse(reason);
    expect(await first).toBe(false);
    expect(service.phase()).toBe(silent);

    const second = service.signIn();
    await refuse(reason);
    expect(await second).toBe(false);
    expect(service.phase()).toBe(visible);
    expect(signInAddresses(context.shell)).toEqual([]);
  });

  it('keeps that too many sign-ins were open, until the next try', async () => {
    create();
    const done = service.open();
    await refuse('too-many');
    await done;
    expect(service.tooMany()).toBe(true);

    void service.signIn();
    expect(service.tooMany()).toBe(false);
    await refuse('no-right');
  });

  it('asks nothing again by itself after a click that found the source unreachable', async () => {
    create();
    const done = service.signIn();
    await refuse('sign-out-pending');
    await done;

    await service.open();
    await vi.advanceTimersByTimeAsync(600_000);

    context.http.expectNone(START_URL);
    expect(service.phase()).toBe('source-unreachable');
  });

  it.each<['open' | 'signIn' | 'afterUnauthorized', boolean]>([
    ['open', true],
    ['afterUnauthorized', true],
    ['signIn', false],
  ])('marks start and finish of %s as background: %s', async (call, background) => {
    create();
    const done = service[call]();
    const start = context.http.expectOne(START_URL);
    expect(start.request.context.get(KC_BACKGROUND_REQUEST)).toBe(background);
    start.flush({ attemptId: ATTEMPT, request: 'REQUEST_sentinel~1.a' });
    await tickShell();
    await post(context.shell, { type: 'sign-in-result', status: 'done', release: RELEASE });
    const finish = context.http.expectOne(FINISH_URL);
    expect(finish.request.context.get(KC_BACKGROUND_REQUEST)).toBe(background);
    finish.flush(null, { status: 204, statusText: 'x' });
    await done;
  });

  it('keeps the form when a quiet retry is refused', async () => {
    create();
    const first = service.open();
    await refuse('unreachable');
    await first;

    const retry = service.retryQuietly();
    await refuse('sign-out-pending');

    expect(await retry).toBe(false);
    expect(service.phase()).toBe('source-unreachable');
  });

  it('leaves only the own sign-in when finish refuses', async () => {
    create();
    const done = service.open();
    await answerStart(context.http);
    await post(context.shell, { type: 'sign-in-result', status: 'done', release: RELEASE });
    context.http.expectOne(FINISH_URL).flush({ reason: 'unreachable' }, { status: 409, statusText: 'Conflict' });
    await tickShell();

    expect(await done).toBe(false);
    expect(service.phase()).toBe('source-unreachable');
  });

  it.each<[Record<string, unknown>, string]>([
    [{ status: 'signed-out' }, 'needs-person'],
    [{ status: 'refused' }, 'own-sign-in'],
    [{ status: 'failed', reason: 'unavailable' }, 'own-sign-in'],
    [{ status: 'failed', reason: 'old-page' }, 'own-sign-in'],
    [{ status: 'failed', reason: 'timeout' }, 'own-sign-in'],
    [{ status: 'failed', reason: 'invalid' }, 'own-sign-in'],
    [{ status: 'failed', reason: 'busy' }, 'needs-person'],
    [{ status: 'failed', reason: 'sign-out-pending' }, 'needs-person'],
  ])('after the silent answer %o stands at %s', async (answer, phase) => {
    create();
    const done = service.open();
    await answerStart(context.http);

    await post(context.shell, { type: 'sign-in-result', ...answer });

    expect(await done).toBe(false);
    expect(service.phase()).toBe(phase);
  });

  it('gives up a silent attempt the shell never answers', async () => {
    create();
    const done = service.open();
    await answerStart(context.http);

    await vi.advanceTimersByTimeAsync(20_000);

    expect(await done).toBe(false);
    expect(service.phase()).toBe('own-sign-in');
  });

  it('ignores a result while no attempt is open', async () => {
    create();
    const done = service.open();
    await answerStart(context.http);
    await post(context.shell, { type: 'sign-in-result', status: 'signed-out' });
    await done;

    await post(context.shell, { type: 'sign-in-result', status: 'done', release: RELEASE });

    expect(service.phase()).toBe('needs-person');
  });

  it('opens only once per document, also when asked again', async () => {
    create();
    const first = service.open();
    const second = service.open();
    await answerStart(context.http);
    await post(context.shell, { type: 'sign-in-result', status: 'signed-out' });
    await Promise.all([first, second]);

    await service.open();

    expect(signInAddresses(context.shell)).toEqual([SILENT_ADDRESS]);
  });

  it('asks visibly on the button, also while a silent attempt runs, and takes only the visible answer', async () => {
    create();
    const silent = service.open();
    await answerStart(context.http);

    const visible = service.signIn();
    expect(service.phase()).toBe('waiting');
    await answerStart(context.http);
    expect(signInAddresses(context.shell)).toEqual([SILENT_ADDRESS, VISIBLE_ADDRESS]);
    await succeed();

    expect(await silent).toBe(false);
    expect(await visible).toBe(true);
  });

  it('waits five minutes for a visible answer and keeps the button after it', async () => {
    create();
    const done = service.signIn();
    await answerStart(context.http);

    await vi.advanceTimersByTimeAsync(300_000);
    expect(service.phase()).toBe('waiting');
    await vi.advanceTimersByTimeAsync(15_000);

    expect(await done).toBe(false);
    expect(service.phase()).toBe('needs-person');
  });

  it('shares one silent attempt between several 401s', async () => {
    create();
    const all = [service.afterUnauthorized(), service.afterUnauthorized(), service.afterUnauthorized()];
    await answerStart(context.http);
    await succeed();

    expect(await Promise.all(all)).toEqual([true, true, true]);
    expect(signInAddresses(context.shell)).toEqual([SILENT_ADDRESS]);
  });

  it('asks no second time for a 401 right after a success, so a broken session cannot loop', async () => {
    create();
    const first = service.afterUnauthorized();
    await answerStart(context.http);
    await succeed();
    await first;

    expect(await service.afterUnauthorized()).toBe(false);
    context.http.expectNone(START_URL);

    await vi.advanceTimersByTimeAsync(60_000);
    const later = service.afterUnauthorized();
    await answerStart(context.http);
    await succeed();
    expect(await later).toBe(true);
  });

  it('asks no second time for a 401 after a failed attempt until a sign-in succeeded', async () => {
    create();
    const first = service.afterUnauthorized();
    await answerStart(context.http);
    await post(context.shell, { type: 'sign-in-result', status: 'signed-out' });
    await first;
    await vi.advanceTimersByTimeAsync(600_000);

    expect(await service.afterUnauthorized()).toBe(false);
    context.http.expectNone(START_URL);

    service.signedIn();
    const later = service.afterUnauthorized();
    await answerStart(context.http);
    await succeed();
    expect(await later).toBe(true);
  });

  it('asks nothing silently after the person signed out, and drops the running attempt', async () => {
    create();
    const running = service.open();
    await answerStart(context.http);

    service.signOutStarted();
    service.signOutEnded();
    await post(context.shell, { type: 'sign-in-result', status: 'done', release: RELEASE });
    context.http.expectNone(FINISH_URL);
    await service.open();
    await service.afterUnauthorized();
    context.http.expectNone(START_URL);

    expect(await running).toBe(false);
    expect(service.phase()).toBe('needs-person');
    const again = service.signIn();
    await answerStart(context.http);
    await succeed();
    expect(await again).toBe(true);
  });

  it('drops a running attempt on the shell\'s signed-out by itself, also in an app without the sign-out service yet', async () => {
    create();
    const attempt = service.open();
    await answerStart(context.http);
    await post(context.shell, { type: 'sign-in-result', status: 'done', release: RELEASE });
    const finish = context.http.expectOne(FINISH_URL);

    await post(context.shell, { type: 'signed-out', ref: 'r1' });

    expect(finish.cancelled).toBe(true);
    expect(await attempt).toBe(false);
    expect(service.phase()).toBe('needs-person');
    await service.afterUnauthorized();
    context.http.expectNone(START_URL);
    void service.signIn();
    context.http.expectOne(START_URL);
  });

  it('retries quietly again once the sign-out was reported, so a later sign-in at the source opens the bar', async () => {
    create();
    service.signOutStarted();
    service.signOutEnded();
    await service.open();
    await service.afterUnauthorized();
    context.http.expectNone(START_URL);

    const retry = service.retryQuietly();
    await answerStart(context.http);
    await succeed();

    expect(await retry).toBe(true);
  });

  it('retries quietly: nothing changes on the page unless it succeeds', async () => {
    create();
    const first = service.open();
    await answerStart(context.http);
    await post(context.shell, { type: 'sign-in-result', status: 'signed-out' });
    await first;

    const retry = service.retryQuietly();
    expect(service.phase()).toBe('needs-person');
    await answerStart(context.http);
    await post(context.shell, { type: 'sign-in-result', status: 'failed', reason: 'unavailable' });
    expect(await retry).toBe(false);
    expect(service.phase()).toBe('needs-person');

    const second = service.retryQuietly();
    await answerStart(context.http);
    await succeed();
    expect(await second).toBe(true);
    expect(service.phase()).toBe('signed-in');
  });

  it('shows the button again when the sign-in surface returns after a success', async () => {
    create();
    const first = service.open();
    await answerStart(context.http);
    await succeed();
    await first;

    await service.open();

    expect(service.phase()).toBe('needs-person');
  });

  it('names the app that signs in as the shell does', async () => {
    create();
    const done = service.open();
    await answerStart(context.http);
    expect(service.sourceName()).toBeNull();

    await post(context.shell, { type: 'roles', self: 'write', roles: [{ role: 'listen', name: 'Alpha', state: 'answers', handover: true }] });
    expect(service.sourceName()).toBe('Alpha');
    await post(context.shell, { type: 'sign-in-result', status: 'signed-out' });
    await done;
  });
});
