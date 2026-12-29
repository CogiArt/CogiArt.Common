// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { kcLockedMinutes } from './kc-locked-minutes.helper';
import {
  HttpBackend,
  HttpClient,
  HttpErrorResponse,
  HttpHeaders,
  HttpXhrBackend,
  provideHttpClient,
  withInterceptors,
} from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { throwError } from 'rxjs';
import { KC_DIALOG_OPENER } from '../../core/dialog';
import { kcTestConfig } from '../../testing/kc-test-config.testing';
import { kcTestTranslation, useEnglish } from '../../testing/kc-translation.testing';
import { SIGNED_OUT, SESSION_URL } from '../shared/auth-test-setup.testing';
import { SessionStateService } from '../shared/session-state.service';
import { KC_OWN_PROOF_ACTIONS } from './kc-own-proof-actions.constants';
import { ownProofContext } from './kc-own-proof-context.helper';
import { KcWindowStep } from './kc-window-step.service';
import { kcOwnProofInterceptor } from './kc-own-proof.interceptor';

const URL_PATH = '/api/app-link/codes';
const PROOF_HEADERS = { 'X-Kc-Fresh-Sign-In': 'proof' };

describe('kcOwnProofInterceptor', () => {
  let answers: (unknown | null)[];
  let asked: { mode: string; errorKey: string | null }[];

  beforeEach(() => {
    answers = [];
    asked = [];
    const open = (_: unknown, options: { configure: (dialog: unknown) => void }) => {
      options.configure({ configure: (question: { mode: string; errorKey: string | null }) => asked.push(question) });
      const answer = answers.shift();
      return { result: answer === null ? Promise.reject(new Error('cancel')) : Promise.resolve(answer), dismiss: () => undefined };
    };
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([kcOwnProofInterceptor])),
        provideHttpClientTesting(),
        { provide: KC_DIALOG_OPENER, useValue: { open } },
      ],
    });
  });

  const http = () => TestBed.inject(HttpClient);
  const controller = () => TestBed.inject(HttpTestingController);
  const settle = () => new Promise((resolve) => setTimeout(resolve));

  const refuse = (status: number, title?: string) =>
    controller().expectOne(() => true).flush(title ? { title } : null, { status, statusText: 'no', headers: PROOF_HEADERS });

  it('marks the requests of a held window step and names it in the dialog', async () => {
    answers = [null];
    TestBed.inject(KcWindowStep).hold({ text: 'step.text', button: 'step.button', target: 'Chat' }, 'PUT');
    http().put(URL_PATH, {}).subscribe({ error: () => undefined });

    const first = controller().expectOne(URL_PATH);
    expect(first.request.headers.get('X-Kc-Window-Step')).toBe('1');
    first.flush(null, { status: 403, statusText: 'no', headers: PROOF_HEADERS });
    await settle();

    expect(asked).toEqual([expect.objectContaining({ action: expect.objectContaining({ target: 'Chat' }) })]);
    TestBed.inject(KcWindowStep).release();
  });

  it('marks only the one request of the step and nothing once that has succeeded', async () => {
    TestBed.inject(KcWindowStep).hold({ text: 'step.text', button: 'step.button' }, 'PUT', URL_PATH);

    http().get(URL_PATH).subscribe();
    const read = controller().expectOne(URL_PATH);
    expect(read.request.headers.has('X-Kc-Window-Step')).toBe(false);
    read.flush(null);
    http().put(URL_PATH, {}).subscribe();
    controller().expectOne(URL_PATH).flush(null);
    http().put(URL_PATH, {}).subscribe();

    expect(controller().expectOne(URL_PATH).request.headers.has('X-Kc-Window-Step')).toBe(false);
    expect(TestBed.inject(KcWindowStep).current()).toBeNull();
  });

  it('sends the same request again with the proof and refuses redirects', async () => {
    answers = [{ password: 'pässword', code: '123456' }];
    let result: unknown;
    http().post(URL_PATH, { sections: [] }).subscribe((value) => (result = value));

    refuse(403);
    await settle();
    const again = controller().expectOne(URL_PATH);
    again.flush({ ok: true });

    const header = again.request.headers.get('Authorization') ?? '';
    const payload = header.replace('KcProof ', '').replaceAll('-', '+').replaceAll('_', '/');
    const text = new TextDecoder().decode(Uint8Array.from(atob(payload), (char) => char.charCodeAt(0)));
    expect(JSON.parse(text)).toEqual({ password: 'pässword', code: '123456' });
    expect(again.request.redirect).toBe('error');
    expect(again.request.body).toEqual({ sections: [] });
    expect(result).toEqual({ ok: true });
  });

  it('asks again after a wrong answer and gives the first refusal on cancel', async () => {
    answers = [{ password: 'wrong', code: '1' }, null];
    let failure: HttpErrorResponse | undefined;
    http().post(URL_PATH, {}).subscribe({ error: (error: HttpErrorResponse) => (failure = error) });

    refuse(403);
    await settle();
    refuse(422);
    await settle();

    expect(asked.map((question) => question.errorKey)).toEqual([null, 'auth.proof.wrong']);
    expect(failure?.status).toBe(403);
    controller().verify();
  });

  it('knows from the answer in how many minutes it works again', () => {
    const after = (value: string | null) => kcLockedMinutes(new HttpErrorResponse({ status: 429, headers: new HttpHeaders(value === null ? {} : { 'Retry-After': value }) }));

    expect([after('125'), after('60'), after('1'), after(null), after('soon'), after('0')]).toEqual([3, 1, 1, undefined, undefined, undefined]);
  });

  it.each([
    [429, undefined, 'locked'],
    [409, 'authenticatorRequired', 'no-authenticator'],
  ])('only tells why on %i and sends nothing more', async (status, title, mode) => {
    answers = [null];
    let failure: HttpErrorResponse | undefined;
    http().post(URL_PATH, {}).subscribe({ error: (error: HttpErrorResponse) => (failure = error) });

    refuse(status, title);
    await settle();

    expect(asked.map((question) => question.mode)).toEqual([mode]);
    expect(failure?.status).toBe(status);
    controller().verify();
  });

  it('never sends a proof to another origin', async () => {
    let failure: HttpErrorResponse | undefined;
    http().post('https://other.example.com/api', {}).subscribe({ error: (error: HttpErrorResponse) => (failure = error) });

    refuse(403);
    await settle();

    expect(asked).toEqual([]);
    expect(failure?.status).toBe(403);
  });

  it('opens one dialog at a time', async () => {
    const waiting: ((value: unknown) => void)[] = [];
    const opener = TestBed.inject(KC_DIALOG_OPENER) as unknown as { open: (...args: unknown[]) => unknown };
    let opened = 0;
    opener.open = () => {
      opened += 1;
      return { result: new Promise((resolve) => waiting.push(resolve)), dismiss: () => undefined };
    };
    http().post(URL_PATH, { first: true }).subscribe();
    http().post(URL_PATH, { second: true }).subscribe();

    const [first, second] = controller().match(URL_PATH);
    first.flush(null, { status: 403, statusText: 'no', headers: PROOF_HEADERS });
    second.flush(null, { status: 403, statusText: 'no', headers: PROOF_HEADERS });
    await settle();
    expect(opened).toBe(1);

    waiting[0]({ password: 'a', code: '1' });
    await settle();
    expect(opened).toBe(2);
    controller().expectOne(URL_PATH).flush(null);
  });

  it('closes the dialog on sign-out and asks no waiting request anything', async () => {
    let opened = 0;
    let dismissed = 0;
    const opener = TestBed.inject(KC_DIALOG_OPENER) as unknown as { open: (...args: unknown[]) => unknown };
    opener.open = () => {
      opened += 1;
      return { result: new Promise(() => undefined), dismiss: () => (dismissed += 1) };
    };
    const failures: number[] = [];
    const post = (body: object) =>
      http().post(URL_PATH, body).subscribe({ error: (error: HttpErrorResponse) => failures.push(error.status) });
    post({ first: true });
    post({ second: true });
    for (const request of controller().match(URL_PATH)) request.flush(null, { status: 403, statusText: 'no', headers: PROOF_HEADERS });
    await settle();

    TestBed.inject(SessionStateService).load().subscribe();
    controller().expectOne(SESSION_URL).flush(SIGNED_OUT);
    TestBed.tick();
    await settle();

    expect([opened, dismissed, failures]).toEqual([1, 1, [403, 403]]);
  });

  it('gives the error that follows a right proof as it is', async () => {
    answers = [{ password: 'a', code: '1' }];
    let failure: HttpErrorResponse | undefined;
    http().post(URL_PATH, {}).subscribe({ error: (error: HttpErrorResponse) => (failure = error) });

    refuse(403);
    await settle();
    controller().expectOne(URL_PATH).flush(null, { status: 500, statusText: 'no' });
    await settle();

    expect(failure?.status).toBe(500);
  });

  it('gives the first refusal when the dialog is closed from outside', async () => {
    answers = [null];
    let failure: HttpErrorResponse | undefined;
    http().post(URL_PATH, {}).subscribe({ error: (error: HttpErrorResponse) => (failure = error) });

    refuse(403);
    await settle();

    expect(failure?.status).toBe(403);
    controller().verify();
  });

  it('says that the code was used already, not that it is wrong', async () => {
    answers = [{ password: 'a', code: '1' }, null];
    http().post(URL_PATH, {}).subscribe({ error: () => undefined });

    refuse(403);
    await settle();
    refuse(422, 'codeUsed');
    await settle();

    expect(asked.map((question) => question.errorKey)).toEqual([null, 'auth.proof.code-used']);
  });

  it('sends no proof over XMLHttpRequest, which would follow redirects', async () => {
    const refusal = new HttpErrorResponse({ status: 403, headers: new HttpHeaders(PROOF_HEADERS), url: URL_PATH });
    let sent = 0;
    const xhr = Object.assign(Object.create(HttpXhrBackend.prototype) as HttpXhrBackend, {
      handle: () => {
        sent += 1;
        return throwError(() => refusal);
      },
    });
    TestBed.overrideProvider(HttpBackend, { useValue: xhr });
    let failure: HttpErrorResponse | undefined;

    http().post(URL_PATH, {}).subscribe({ error: (error: HttpErrorResponse) => (failure = error) });
    await settle();

    expect([sent, asked.length, failure?.status]).toEqual([1, 0, 403]);
  });

  it('hands the action of the request to the dialog', async () => {
    answers = [null];
    const context = ownProofContext(KC_OWN_PROOF_ACTIONS.appRevoke, 'Home App');
    http().post(URL_PATH, {}, { context }).subscribe({ error: () => undefined });

    refuse(403);
    await settle();

    expect((asked[0] as { action?: unknown }).action).toMatchObject({ text: KC_OWN_PROOF_ACTIONS.appRevoke.text, target: 'Home App' });
  });

  it('leaves every other answer alone', async () => {
    let failure: HttpErrorResponse | undefined;
    http().post(URL_PATH, {}).subscribe({ error: (error: HttpErrorResponse) => (failure = error) });

    controller().expectOne(URL_PATH).flush(null, { status: 403, statusText: 'no', headers: { 'X-Kc-Fresh-Sign-In': 'required' } });
    await settle();

    expect(asked).toEqual([]);
    expect(failure?.status).toBe(403);
  });
});

describe('kcOwnProofInterceptor with the real dialog', () => {
  afterEach(() => {
    TestBed.resetTestingModule();
    document.querySelectorAll('ngb-modal-window, ngb-modal-backdrop').forEach((element) => element.remove());
  });

  it('shows the action of the request and its host in the dialog', async () => {
    TestBed.configureTestingModule({
      providers: [kcTestConfig(), kcTestTranslation(), provideHttpClient(withInterceptors([kcOwnProofInterceptor])), provideHttpClientTesting()],
    });
    useEnglish();
    const context = ownProofContext(KC_OWN_PROOF_ACTIONS.providerAdd, { target: 'My AI', host: 'api.example.org' });
    TestBed.inject(HttpClient).post('/api/llm/providers', {}, { context }).subscribe({ error: () => undefined });
    TestBed.inject(HttpTestingController).expectOne('/api/llm/providers').flush(null, { status: 403, statusText: 'no', headers: { 'X-Kc-Fresh-Sign-In': 'proof' } });
    await new Promise((resolve) => setTimeout(resolve));
    TestBed.tick();

    expect(document.body.querySelector('#kc-own-proof-action')?.textContent).toContain('My AI');
    expect(document.body.querySelector('#kc-own-proof-host')?.textContent).toContain('api.example.org');
  });
});
