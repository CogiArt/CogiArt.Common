// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpErrorResponse } from '@angular/common/http';
import { ErrorHandler } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { KcLinkedSignInService } from './kc-linked-sign-in.service';
import { KcSignInAnswerService } from './kc-sign-in-answer.service';
import {
  answerStart,
  APPROVE_URL,
  configureLinkedSignIn,
  FINISH_URL,
  post,
  RELEASE,
  REQUEST,
  tickShell,
} from './linked-sign-in.testing';

const SECRETS = /_sentinel/;
const CONSOLE_METHODS = ['log', 'info', 'warn', 'error', 'debug', 'trace'] as const;

const readable = (value: unknown): string =>
  value instanceof Error || value instanceof HttpErrorResponse
    ? `${String(value)} ${value.message} ${JSON.stringify(value)} ${'stack' in value ? value.stack : ''}`
    : Array.isArray(value)
      ? value.map(readable).join(' ')
      : String(JSON.stringify(value));

describe('request and release values of the shared sign-in', () => {
  const written: unknown[] = [];

  beforeEach(() => {
    vi.useFakeTimers();
    written.length = 0;
    for (const method of CONSOLE_METHODS) vi.spyOn(console, method).mockImplementation((...args) => void written.push(args));
    vi.spyOn(Storage.prototype, 'setItem').mockImplementation((key, value) => void written.push([key, value]));
  });
  afterEach(() => {
    vi.restoreAllMocks();
    vi.useRealTimers();
    TestBed.resetTestingModule();
  });

  const setUp = () => {
    const handled: unknown[] = [];
    const errorHandler = { provide: ErrorHandler, useValue: { handleError: (error: unknown) => handled.push(error) } };
    const context = configureLinkedSignIn({}, [provideRouter([]), errorHandler]);
    return { ...context, handled };
  };
  const leaked = (handled: unknown[]): boolean =>
    SECRETS.test(readable(written)) || SECRETS.test(readable(handled)) || SECRETS.test(TestBed.inject(Router).url);

  it.each([
    [204, null],
    [409, { reason: 'unreachable' }],
    [500, `failed for ${RELEASE}`],
  ])('reach no log, storage, router address or error while finish answers %s', async (status, body) => {
    const { shell, http, handled } = setUp();
    const service = TestBed.inject(KcLinkedSignInService);
    const done = service.open();
    await answerStart(http);
    await post(shell, { type: 'sign-in-result', status: 'done', release: RELEASE });
    http.expectOne(FINISH_URL).flush(body, { status, statusText: 'x' });
    await tickShell();
    await done;

    expect(leaked(handled)).toBe(false);
    expect(shell.navigations.filter((url) => url.split('#')[0].includes('_sentinel'))).toEqual([]);
  });

  it('reach nothing for a malformed answer of the shell', async () => {
    const { shell, http, handled } = setUp();
    const done = TestBed.inject(KcLinkedSignInService).open();
    await answerStart(http);
    await post(shell, { type: 'sign-in-result', status: 'done', release: `${RELEASE} <` });
    await vi.advanceTimersByTimeAsync(20_000);
    await done;

    http.expectNone(FINISH_URL);
    expect(leaked(handled)).toBe(false);
  });

  it.each([
    [200, { status: 'done', release: RELEASE }],
    [500, `failed for ${REQUEST}`],
  ])('reach nothing on the answering side while approve answers %s', async (status, body) => {
    const { shell, http, handled } = setUp();
    TestBed.inject(KcSignInAnswerService).start();
    await tickShell();
    await post(shell, { type: 'sign-in-request', ref: '1', from: 'write', mode: 'silent', request: REQUEST });
    http.expectOne(APPROVE_URL).flush(body, { status, statusText: 'x' });
    await tickShell();

    expect(leaked(handled)).toBe(false);
    expect(shell.navigations.filter((url) => url.split('#')[0].includes('_sentinel'))).toEqual([]);
  });

  it.each<[string, (handled: unknown[]) => void]>([
    ['the console', () => console.warn(RELEASE)],
    ['an error on the console', () => console.error(new Error(REQUEST))],
    ['the storage', () => localStorage.setItem('key', RELEASE)],
    ['a handled error', () => TestBed.inject(ErrorHandler).handleError(new Error(`failed for ${RELEASE}`))],
  ])('notices a leak into %s (the check itself)', (_place, leak) => {
    const { handled } = setUp();
    leak(handled);

    expect(leaked(handled)).toBe(true);
  });
});
