// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpTestingController } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { KcShellBridgeService, KcShellMessage } from '../../core';
import { settle, textOf, typeInto } from '../../testing/dom.testing';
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

  it('offers no password where the owner signs in at the house', async () => {
    await create(false, true);

    expect(field('kc-sign-in-password')).toBeNull();
    expect(host.querySelector('#kc-sign-in-at-house')).not.toBeNull();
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
});