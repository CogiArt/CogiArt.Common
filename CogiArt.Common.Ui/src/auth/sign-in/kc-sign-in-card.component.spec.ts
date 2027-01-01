// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpTestingController } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { KcShellBridgeService, KcShellMessage } from '../../core';
import { KC_STORAGE_PREFIX } from '../../core/kc-tokens';
import { settle, textOf, typeInto } from '../../testing/dom.testing';
import { kcFollowSignOutWindows } from '../linked-sign-in/kc-follow-sign-out-windows.helper';
import { configureAuthTest, SESSION_URL, SIGNED_OUT } from '../shared/auth-test-setup.testing';
import { SessionStateService } from '../shared/session-state.service';
import { KcSignInCardComponent } from './kc-sign-in-card.component';

const LOGIN_URL = '/api/session/login';
const PASSWORD = 'correct horse battery';

describe('KcSignInCardComponent', () => {
  let fixture: ComponentFixture<KcSignInCardComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let signedIn: number;
  let post: (message: unknown) => void;

  const create = async (secondFactorRequired = false, signInAtHouse = false): Promise<void> => {
    http = configureAuthTest(KcSignInCardComponent).http;
    const bridge = TestBed.inject(KcShellBridgeService);
    const listeners: ((message: KcShellMessage) => void)[] = [];
    vi.spyOn(bridge, 'onMessage').mockImplementation((listener) => {
      listeners.push(listener);
      return () => undefined;
    });
    post = (message) => listeners.forEach((listener) => listener(message as KcShellMessage));
    TestBed.inject(SessionStateService).load().subscribe();
    http.expectOne(SESSION_URL).flush({ ...SIGNED_OUT, secondFactorRequired, signInAtHouse });
    fixture = TestBed.createComponent(KcSignInCardComponent);
    host = fixture.nativeElement as HTMLElement;
    signedIn = 0;
    fixture.componentInstance.signedIn.subscribe(() => signedIn++);
    await settle(fixture);
  };
  const field = (id: string): HTMLInputElement => host.querySelector(`#${id}`) as HTMLInputElement;
  const submit = async (): Promise<void> => {
    (host.querySelector('#kc-sign-in-submit') as HTMLButtonElement).click();
    await settle(fixture);
  };
  const type = async (id: string, value: string): Promise<void> => {
    typeInto(field(id), value);
    await settle(fixture);
  };

  afterEach(() => {
    http.verify();
    TestBed.resetTestingModule();
  });

  it('offers no password where the owner signs in at the house, but in a plain browser the button that leads there', async () => {
    await create(false, true);
    http.expectOne('/api/app-link/sign-in/source').flush({ name: 'Home', returnOrigin: null });
    await settle(fixture);

    expect(field('kc-sign-in-password')).toBeNull();
    expect(host.querySelector('#kc-sign-in-at-house #kc-house-sign-in')).not.toBeNull();
  });

  it('keeps the sentence and offers no way through the address where the shell passes the sign-in on', async () => {
    (window as unknown as Record<string, unknown>)['__KC_SHELL__'] = { contract: 2 };
    const passes = vi.spyOn(KcShellBridgeService.prototype, 'passesSignIn').mockReturnValue(true);
    try {
      await create(false, true);

      expect(textOf(host.querySelector('#kc-sign-in-at-house'))).not.toContain('Update');
      expect(host.querySelector('#kc-house-sign-in')).toBeNull();
      http.expectNone('/api/app-link/sign-in/source');
    } finally {
      passes.mockRestore();
      delete (window as unknown as Record<string, unknown>)['__KC_SHELL__'];
    }
  });

  it('asks for a newer client where the shell passes no sign-in on', async () => {
    (window as unknown as Record<string, unknown>)['__KC_SHELL__'] = { contract: 2 };
    try {
      await create(false, true);

      expect(textOf(host.querySelector('#kc-sign-in-at-house'))).toBe('Update the desktop client, then start again.');
    } finally {
      delete (window as unknown as Record<string, unknown>)['__KC_SHELL__'];
    }
  });

  it.each([
    ['says that nobody is signed in', () => http.expectOne(SESSION_URL).flush(SIGNED_OUT)],
    ['cannot be read', () => http.expectOne(SESSION_URL).flush(null, { status: 503, statusText: 'x' })],
  ])('keeps a half-typed password when another window tells of a sign-in and the server %s', async (_name, answer) => {
    await create();
    TestBed.runInInjectionContext(() => kcFollowSignOutWindows());
    await type('kc-sign-in-password', PASSWORD);
    const other = new BroadcastChannel(`${TestBed.inject(KC_STORAGE_PREFIX)}sign-out`);
    const load = vi.spyOn(TestBed.inject(SessionStateService), 'load');

    other.postMessage('signed-in');
    await vi.waitFor(() => expect(load).toHaveBeenCalledTimes(1));
    other.close();
    answer();
    await settle(fixture);

    expect(field('kc-sign-in-password').value).toBe(PASSWORD);
    expect(field('kc-sign-in-password').disabled).toBe(false);
  });

  it('aborts a running sign-in when the shell signs out, and reports no success', async () => {
    await create();
    await type('kc-sign-in-password', PASSWORD);
    await submit();
    const login = http.expectOne(LOGIN_URL);

    post({ kc: 2, type: 'signed-out', ref: 'r1' });
    await settle(fixture);

    expect(login.cancelled).toBe(true);
    expect(signedIn).toBe(0);
    expect(field('kc-sign-in-password').value).toBe('');
    expect(field('kc-sign-in-password').disabled).toBe(false);
  });

  it('signs in with the password alone, loads the session state again, emits and clears the field', async () => {
    await create();
    expect(field('kc-sign-in-code')).toBeNull();
    await type('kc-sign-in-password', PASSWORD);

    await submit();
    const post = http.expectOne(LOGIN_URL);
    expect(post.request.body).toEqual({ password: PASSWORD });
    post.flush(null, { status: 204, statusText: 'No Content' });
    http.expectOne(SESSION_URL).flush({ ...SIGNED_OUT, state: 'SignedIn' });
    await settle(fixture);

    expect(signedIn).toBe(1);
    expect(field('kc-sign-in-password').value).toBe('');
  });

  it('asks for the code when the API says a code is required, then sends a code or a recovery code', async () => {
    await create();
    await type('kc-sign-in-password', PASSWORD);
    await submit();
    http.expectOne(LOGIN_URL).flush({ errors: { Code: ['required'] } }, { status: 400, statusText: 'Bad Request' });
    await settle(fixture);
    expect(textOf(host.querySelector('#kc-sign-in-error'))).toContain('Enter the code from your authenticator app');
    expect(field('kc-sign-in-code')).not.toBeNull();

    await type('kc-sign-in-password', PASSWORD);
    await type('kc-sign-in-code', ' 123456 ');
    await submit();
    const withCode = http.expectOne(LOGIN_URL);
    expect(withCode.request.body).toEqual({ password: PASSWORD, code: '123456' });
    withCode.flush(null, { status: 401, statusText: 'Unauthorized' });
    await settle(fixture);

    (host.querySelector('#kc-sign-in-switch') as HTMLButtonElement).click();
    await settle(fixture);
    await type('kc-sign-in-password', PASSWORD);
    await type('kc-sign-in-code', 'ABCDE-FGHIJ');
    await submit();
    const withRecoveryCode = http.expectOne(LOGIN_URL);
    expect(withRecoveryCode.request.body).toEqual({ password: PASSWORD, recoveryCode: 'ABCDE-FGHIJ' });
    withRecoveryCode.flush(null, { status: 401, statusText: 'Unauthorized' });
  });

  it('names the password alone only where there is no second step', async () => {
    await create();
    await type('kc-sign-in-password', PASSWORD);
    await submit();
    http.expectOne(LOGIN_URL).flush(null, { status: 401, statusText: 'Unauthorized' });
    await settle(fixture);

    expect(textOf(host.querySelector('#kc-sign-in-error'))).toBe('The sign-in did not work. Check your password.');
  });

  it('does not say what was wrong where there is a second step', async () => {
    await create(true);
    await type('kc-sign-in-password', PASSWORD);
    await type('kc-sign-in-code', '123456');
    await submit();
    http.expectOne(LOGIN_URL).flush(null, { status: 401, statusText: 'Unauthorized' });
    await settle(fixture);

    expect(textOf(host.querySelector('#kc-sign-in-error'))).toBe('The sign-in did not work. Check the password and the code.');
  });

  it('shows the same hint about a lost phone or password with and without a second step', async () => {
    const seen: string[] = [];
    for (const secondFactor of [false, true]) {
      await create(secondFactor);
      seen.push(textOf(host.querySelector('#kc-sign-in-help')));
      http.verify();
      TestBed.resetTestingModule();
    }
    await create();

    expect(seen[0]).toContain('recovery code');
    expect(seen[1]).toBe(seen[0]);
  });

  it('shows the code field at once for an owner with an authenticator and tells the wait of a lock', async () => {
    await create(true);
    expect(field('kc-sign-in-code')).not.toBeNull();
    await type('kc-sign-in-password', PASSWORD);
    await submit();
    http.expectOne(LOGIN_URL).flush(null, { status: 429, statusText: 'Too Many', headers: { 'Retry-After': '30' } });
    await settle(fixture);

    expect(textOf(host.querySelector('#kc-sign-in-error'))).toBe('Too many attempts. Wait 30 seconds, then try again.');
    expect(signedIn).toBe(0);
  });
  it('says before the recovery code is sent what it ends, and nothing of it on the usual way', async () => {
    await create(true);
    const hint = (): HTMLElement | null => host.querySelector('#kc-sign-in-recovery-hint');
    expect(hint()).toBeNull();
    expect(field('kc-sign-in-code').hasAttribute('aria-describedby')).toBe(false);

    (host.querySelector('#kc-sign-in-switch') as HTMLButtonElement).click();
    await settle(fixture);

    expect(textOf(hint())).toBe('Signing in with a recovery code signs out all other devices and deletes all passkeys.');
    expect(field('kc-sign-in-code').getAttribute('aria-describedby')).toBe('kc-sign-in-recovery-hint');
  });

  it('gives the switch to the recovery code room at its sides', async () => {
    await create(true);

    const style = getComputedStyle(host.querySelector('#kc-sign-in-switch') as HTMLElement);
    for (const side of [style.paddingLeft, style.paddingRight]) expect(side).toContain('--space');
  });

});