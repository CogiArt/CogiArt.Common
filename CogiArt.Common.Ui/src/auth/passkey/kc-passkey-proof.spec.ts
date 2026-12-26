// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpClient, HttpErrorResponse, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { KC_DIALOG_OPENER } from '../../core/dialog';
import { KC_FRAME_OUTSIDE } from '../../frame/outside/kc-frame-outside.token';
import { kcOwnProofInterceptor } from '../own-proof/kc-own-proof.interceptor';
import { KC_OWN_PROOF_SMALL_WINDOW } from '../own-proof/kc-own-proof-small-window.token';
import { KcPasskeyBrowser } from './kc-passkey-browser.service';

const URL_PATH = '/api/mcp/tokens?x=1';
const PROOF_URL = '/api/session/passkeys/proof';
const OFFERED = { 'X-Kc-Fresh-Sign-In': 'proof', 'X-Kc-Passkey': 'offered' };

const decode = (header: string): unknown =>
  JSON.parse(new TextDecoder().decode(Uint8Array.from(atob(header.replace('KcProof ', '').replaceAll('-', '+').replaceAll('_', '/')), (char) => char.charCodeAt(0))));

describe('kcOwnProofInterceptor with a passkey', () => {
  let answers: (unknown | null)[];
  let asked: { mode: string; errorKey: string | null }[];
  let smallWindow: boolean;
  let inFrame: boolean;

  const setup = (): void => {
    const open = (_: unknown, options: { configure: (dialog: unknown) => void }) => {
      options.configure({ configure: (question: { mode: string; errorKey: string | null }) => asked.push(question) });
      const answer = answers.shift() ?? null;
      return { result: answer === null ? Promise.reject(new Error('cancel')) : Promise.resolve(answer), dismiss: () => undefined };
    };
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([kcOwnProofInterceptor])),
        provideHttpClientTesting(),
        { provide: KC_DIALOG_OPENER, useValue: { open } },
        { provide: KC_OWN_PROOF_SMALL_WINDOW, useValue: smallWindow },
        ...(inFrame ? [{ provide: KC_FRAME_OUTSIDE, useValue: {} }] : []),
        { provide: KcPasskeyBrowser, useValue: { available: true, use: () => Promise.resolve({ id: 'key' }) } },
      ],
    });
  };

  beforeEach(() => {
    answers = [];
    asked = [];
    smallWindow = true;
    inFrame = false;
  });

  const controller = () => TestBed.inject(HttpTestingController);
  const settle = () => new Promise((resolve) => setTimeout(resolve, 20));
  // The hash of the body is computed outside the test's clock: wait for the request instead of a fixed time.
  const arrives = (url: string) => vi.waitFor(() => controller().expectOne(url), { timeout: 5000 });
  const send = (seen: { result?: unknown; failure?: HttpErrorResponse }) =>
    TestBed.inject(HttpClient)
      .post(URL_PATH, { name: 'ä' })
      .subscribe({ next: (value) => (seen.result = value), error: (error: HttpErrorResponse) => (seen.failure = error) });
  const refuse = async (status: number, title: string | null, headers: Record<string, string>) =>
    (await arrives(URL_PATH)).flush(title ? { title } : null, { status, statusText: 'no', headers });

  it('proves exactly the request with the passkey: method, path with query and the hash of the sent bytes', async () => {
    setup();
    answers = ['passkey'];
    const seen: { result?: unknown } = {};
    send(seen);

    await refuse(403, null, OFFERED);
    await settle();
    const proof = (await arrives(PROOF_URL));
    const digest = new Uint8Array(await crypto.subtle.digest('SHA-256', new TextEncoder().encode('{"name":"ä"}')));
    expect(proof.request.body).toEqual({
      method: 'POST',
      path: URL_PATH,
      bodySha256: btoa(String.fromCharCode(...digest)).replaceAll('+', '-').replaceAll('/', '_').replaceAll('=', ''),
    });
    proof.flush({ challengeId: 'c1', options: {}, expiresUtc: 'x' });
    const again = await arrives(URL_PATH);
    expect(decode(again.request.headers.get('Authorization') ?? '')).toEqual({ passkey: { challengeId: 'c1', credential: { id: 'key' } } });
    expect(again.request.redirect).toBe('error');
    again.flush({ ok: true });

    expect(seen.result).toEqual({ ok: true });
    expect(asked.map((question) => question.mode)).toEqual(['passkey']);
  });

  it('asks again with a new challenge after a refused passkey, and never for password and code in a small window', async () => {
    setup();
    answers = ['passkey', 'passkey', null];
    const seen: { failure?: HttpErrorResponse } = {};
    send(seen);

    await refuse(403, null, OFFERED);
    await settle();
    (await arrives(PROOF_URL)).flush({ challengeId: 'c1', options: {}, expiresUtc: 'x' });
    await settle();
    await refuse(422, 'passkeyRefused', {});
    await settle();
    (await arrives(PROOF_URL)).flush({ challengeId: 'c2', options: {}, expiresUtc: 'x' });
    await settle();
    await refuse(403, 'passwordAndCodeRequired', {});
    await settle();

    expect(asked.map((question) => question.mode)).toEqual(['passkey', 'passkey', 'whole-page']);
    expect(seen.failure?.status).toBe(403);
    controller().verify();
  });

  it.each([
    ['with a passkey on offer', 403, null, OFFERED],
    ['without one', 403, null, { 'X-Kc-Fresh-Sign-In': 'proof' }],
    ['without an authenticator', 409, 'authenticatorRequired', { 'X-Kc-Fresh-Sign-In': 'proof' }],
    ['while it is locked', 429, null, { 'X-Kc-Fresh-Sign-In': 'proof' }],
  ] as [string, number, string | null, Record<string, string>][])('inside the frame asks nothing and calls no passkey route %s', async (_, status, title, headers) => {
    inFrame = true;
    smallWindow = false;
    setup();
    const seen: { failure?: HttpErrorResponse } = {};
    send(seen);

    await refuse(status, title, headers);
    await settle();

    expect(asked).toEqual([]);
    expect(seen.failure?.status).toBe(status);
    controller().verify();
  });

  it('leads a small window to the whole page for a body no passkey can be bound to', async () => {
    setup();
    let failure: HttpErrorResponse | undefined;
    TestBed.inject(HttpClient)
      .post(URL_PATH, new FormData())
      .subscribe({ error: (error: HttpErrorResponse) => (failure = error) });

    await refuse(403, null, OFFERED);
    await settle();

    expect(asked.map((question) => question.mode)).toEqual(['whole-page']);
    expect(failure?.status).toBe(403);
    controller().verify();
  });

  it('offers password and code instead on the whole page', async () => {
    smallWindow = false;
    setup();
    answers = ['password', { password: 'p', code: '1' }];
    const seen: { result?: unknown } = {};
    send(seen);

    await refuse(403, null, OFFERED);
    const again = await arrives(URL_PATH);
    expect(decode(again.request.headers.get('Authorization') ?? '')).toEqual({ password: 'p', code: '1' });
    again.flush({ ok: true });

    expect(asked.map((question) => question.mode)).toEqual(['passkey', 'confirm']);
  });
});
