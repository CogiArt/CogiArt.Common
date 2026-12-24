// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { TestBed } from '@angular/core/testing';
import { KC_BACKGROUND_REQUEST } from '../../core';
import { KcSignInAnswerService } from './kc-sign-in-answer.service';
import {
  APPROVE_URL,
  configureLinkedSignIn,
  LinkedSignInContext,
  LinkedSignInShell,
  LISTEN,
  post,
  RELEASE,
  REQUEST,
  signInAddresses,
  tickShell,
} from './linked-sign-in.testing';

const request = (mode: string, ref = '7'): Record<string, unknown> => ({ type: 'sign-in-request', ref, from: 'write', mode, request: REQUEST });
const result = (status: string, ref = '7'): string => `/__shell/sign-in-result?ref=${ref}&status=${status}`;

describe('KcSignInAnswerService', () => {
  let context: LinkedSignInContext;
  let service: KcSignInAnswerService;

  const create = async (shell?: LinkedSignInShell): Promise<void> => {
    context = configureLinkedSignIn(shell);
    service = TestBed.inject(KcSignInAnswerService);
    service.start();
    await tickShell();
  };
  const approve = async (body: Record<string, unknown> | string | null, status = 200): Promise<void> => {
    const call = context.http.expectOne(APPROVE_URL);
    expect(call.request.body).toEqual({ request: REQUEST });
    call.flush(body, { status, statusText: 'x' });
    await tickShell();
  };

  beforeEach(() => vi.useFakeTimers());
  afterEach(() => {
    context.http.verify();
    vi.useRealTimers();
    TestBed.resetTestingModule();
  });

  it('listens and answers a silent request with the release value in the fragment', async () => {
    await create();
    expect(context.shell.navigations).toEqual([LISTEN]);

    await post(context.shell, request('silent'));
    await approve({ status: 'done', release: RELEASE });

    expect(signInAddresses(context.shell)).toEqual([`${result('done')}#${RELEASE}`]);
  });

  it.each([
    ['https://app.example', { request: REQUEST, askingOrigin: 'https://app.example' }],
    ['https://app.example/path', { request: REQUEST }],
    [undefined, { request: REQUEST }],
  ])('passes on the asking origin the shell reports: %s', async (origin, body) => {
    await create();

    await post(context.shell, { ...request('silent'), origin });
    const call = context.http.expectOne(APPROVE_URL);

    expect(call.request.body).toEqual(body);
    call.flush({ status: 'refused' });
    await tickShell();
  });

  it.each<[Record<string, unknown> | string, number, string]>([
    [{ status: 'signed-out' }, 200, 'signed-out'],
    ['', 401, 'signed-out'],
    [{ status: 'refused' }, 200, 'refused'],
    [{ status: 'done' }, 200, 'refused'],
    ['', 500, 'refused'],
  ])('answers a silent request at once: %o %s -> %s', async (body, status, expected) => {
    await create();
    await post(context.shell, request('silent'));

    await approve(body, status);

    expect(signInAddresses(context.shell)).toEqual([result(expected)]);
  });

  it.each([
    ['silent', true],
    ['visible', false],
  ])('marks the approve of a %s request as background: %s', async (mode, background) => {
    await create();
    await post(context.shell, request(mode));

    const call = context.http.expectOne(APPROVE_URL);

    expect(call.request.context.get(KC_BACKGROUND_REQUEST)).toBe(background);
    call.flush({ status: 'refused' });
    await tickShell();
  });

  it('takes a number only once per document', async () => {
    await create();
    await post(context.shell, request('silent'));
    await approve({ status: 'signed-out' });

    await post(context.shell, request('silent'));

    context.http.expectNone(APPROVE_URL);
    expect(signInAddresses(context.shell)).toHaveLength(1);
  });

  it('keeps a visible request until the person has signed in, and never answers signed-out to it', async () => {
    await create();
    await post(context.shell, request('visible'));
    await approve({ status: 'signed-out' });
    expect(service.pending()).toBe(true);
    expect(signInAddresses(context.shell)).toEqual([]);

    service.signedIn();
    await approve({ status: 'done', release: RELEASE });

    expect(service.pending()).toBe(false);
    expect(signInAddresses(context.shell)).toEqual([`${result('done')}#${RELEASE}`]);
  });

  it('asks again when the person signed in while the first question was under way', async () => {
    await create();
    await post(context.shell, request('visible'));
    service.signedIn();

    await approve({ status: 'signed-out' });
    await approve({ status: 'done', release: RELEASE });

    expect(signInAddresses(context.shell)).toEqual([`${result('done')}#${RELEASE}`]);
  });

  it('drops a waiting request on a sign-out', async () => {
    await create();
    await post(context.shell, request('visible'));
    await approve({ status: 'signed-out' });

    await post(context.shell, { type: 'signed-out', ref: '1' });
    service.signedIn();

    expect(service.pending()).toBe(false);
    context.http.expectNone(APPROVE_URL);
  });

  it('keeps a visible request that follows a sign-out at once', async () => {
    await create();

    context.shell.post({ kc: 2, type: 'signed-out', ref: 'r1' });
    await post(context.shell, request('visible'));
    await approve({ status: 'signed-out' });

    expect(service.pending()).toBe(true);
  });

  it('ignores a message of the page itself: only the shell channel is heard', async () => {
    await create();

    window.dispatchEvent(new MessageEvent('message', { data: { kc: 2, ...request('silent') } }));
    await tickShell();

    context.http.expectNone(APPROVE_URL);
    expect(signInAddresses(context.shell)).toEqual([]);
  });

  it.each<[string, LinkedSignInShell]>([
    ['a plain browser', { contract: null }],
    ['a shell without signIn', { signIn: false }],
  ])('does nothing at all in %s', async (_name, shell) => {
    await create(shell);

    context.shell.post({ kc: 2, ...request('silent') });
    await tickShell();

    context.http.expectNone(APPROVE_URL);
    expect(context.shell.navigations).toEqual([]);
    expect(context.shell.listeners()).toBe(0);
  });

  it('answers nothing before start, so an asking app never answers', async () => {
    context = configureLinkedSignIn();
    service = TestBed.inject(KcSignInAnswerService);

    context.shell.post({ kc: 2, ...request('silent') });
    await tickShell();

    context.http.expectNone(APPROVE_URL);
  });
});
