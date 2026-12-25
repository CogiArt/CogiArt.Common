// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpTestingController } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { settle, textOf, typeInto } from '../../testing/dom.testing';
import { AuthTestContext, configureAuthTest, SESSION_URL, SIGNED_OUT } from '../shared/auth-test-setup.testing';
import { SecondFactorStatus } from '../shared/second-factor-status.interface';
import { KcTotpCardComponent } from './kc-totp-card.component';
import { KcUnsavedInputService } from '../../core';

const STATUS_URL = '/api/session/second-factor';
const OFF: SecondFactorStatus = { totpEnabled: false, totpEnrolledUtc: null, recoveryCodesLeft: 0, canDisable: false, replaceNeedsCurrentCode: false };
const ON: SecondFactorStatus = { totpEnabled: true, totpEnrolledUtc: '2026-12-18T09:00:00Z', recoveryCodesLeft: 10, canDisable: true, replaceNeedsCurrentCode: true };
const ENROLMENT = { secret: 'JBSWY3DPEHPK3PXP', otpAuthUri: 'otpauth://totp/Test:owner?secret=JBSWY3DPEHPK3PXP', expiresUtc: 'x', enrolmentId: null };

describe('KcTotpCardComponent', () => {
  let fixture: ComponentFixture<KcTotpCardComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let context: AuthTestContext;

  const create = async (status: SecondFactorStatus): Promise<void> => {
    context = configureAuthTest(KcTotpCardComponent);
    http = context.http;
    fixture = TestBed.createComponent(KcTotpCardComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
    http.expectOne(STATUS_URL).flush(status);
    await settle(fixture);
  };
  const click = async (id: string): Promise<void> => {
    (host.querySelector(`#${id}`) as HTMLButtonElement).click();
    await settle(fixture);
  };
  const type = async (id: string, value: string): Promise<void> => {
    typeInto(host.querySelector(`#${id}`) as HTMLInputElement, value);
    await settle(fixture);
  };

  afterEach(() => {
    http.verify();
    TestBed.resetTestingModule();
  });

  it('with the own proof asks for no current code and warns of a lost phone at the set-up', async () => {
    await create({ ...ON, replaceNeedsCurrentCode: false, ownProof: true });
    expect(host.querySelector('#kc-totp-code')).toBeNull();

    await click('kc-totp-disable');
    const disable = http.expectOne('/api/session/totp/disable');
    expect(disable.request.body).toEqual({ code: undefined });
    disable.flush(null);
    await settle(fixture);
    http.expectOne(STATUS_URL).flush({ ...OFF, ownProof: true });
    http.expectOne(SESSION_URL).flush({ ...SIGNED_OUT, state: 'SignedIn' });
    await settle(fixture);

    await click('kc-totp-start');
    http.expectOne('/api/session/totp/enrolment').flush({ ...ENROLMENT, ownProof: true });
    await settle(fixture);
    expect(host.querySelector('#kc-totp-lost-phone')).not.toBeNull();
    const hint = host.querySelector('#kc-totp-lost-phone') as HTMLElement;
    expect((host.querySelector('kc-qr-code') as HTMLElement).nextElementSibling).toBe(hint);
    expect(hint.compareDocumentPosition(host.querySelector('#kc-totp-confirm-code') as Node) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
  });

  it('sets up the authenticator: QR code and secret, confirm with the code, recovery codes once, then the new state', async () => {
    await create(OFF);
    expect(textOf(host.querySelector('#kc-totp-state'))).toContain('Off');

    await click('kc-totp-start');
    const start = http.expectOne('/api/session/totp/enrolment');
    expect(start.request.body).toEqual({ currentCode: undefined });
    start.flush(ENROLMENT);
    await settle(fixture);
    expect(textOf(host.querySelector('#kc-totp-secret'))).toBe(ENROLMENT.secret);

    await type('kc-totp-confirm-code', '123456');
    await click('kc-totp-confirm');
    const confirm = http.expectOne('/api/session/totp');
    expect(confirm.request.body).toEqual({ code: '123456' });
    confirm.flush({ recoveryCodes: ['AAAAA-BBBBB'] });
    http.expectOne(STATUS_URL).flush(ON);
    http.expectNone(SESSION_URL);
    await settle(fixture);

    expect(textOf(host.querySelector('#kc-recovery-list'))).toBe('AAAAA-BBBBB');
    expect(textOf(host.querySelector('#kc-totp-others-ended'))).toBe('Only this session stays signed in here. If there were others, they were ended.');
    expect(host.querySelector('#kc-totp-secret')).toBeNull();
    expect(context.notifier.success).not.toHaveBeenCalled();
    expect(fixture.componentInstance.showsRecoveryCodes()).toBe(true);
    await click('kc-recovery-dismiss');
    expect(fixture.componentInstance.showsRecoveryCodes()).toBe(false);
    http.expectOne(SESSION_URL).flush({ ...SIGNED_OUT, state: 'SignedIn', secondFactorRequired: true });
    await settle(fixture);
    expect(textOf(host.querySelector('#kc-totp-left'))).toContain('10');
  });

  it('does not call the code or the password wrong when the sign-in changed during the set-up', async () => {
    const errorAfter = async (status: number): Promise<string> => {
      await type('kc-totp-confirm-code', '123456');
      await click('kc-totp-confirm');
      http.expectOne('/api/session/totp').flush(null, { status, statusText: 'x' });
      await settle(fixture);
      return textOf(host.querySelector('#kc-totp-error'));
    };
    await create(OFF);
    await click('kc-totp-start');
    http.expectOne('/api/session/totp/enrolment').flush(ENROLMENT);
    await settle(fixture);

    const wrongPasswordOrCode = await errorAfter(401);
    const wrongCode = await errorAfter(422);
    const changed = await errorAfter(409);

    expect(changed).not.toBe('');
    expect(changed).not.toContain('auth.error');
    expect([wrongPasswordOrCode, wrongCode]).not.toContain(changed);
  });

  it('closes the started set-up on a 409 and keeps the message', async () => {
    await create(OFF);
    await click('kc-totp-start');
    http.expectOne('/api/session/totp/enrolment').flush(ENROLMENT);
    await settle(fixture);
    await type('kc-totp-confirm-code', '123456');
    await click('kc-totp-confirm');
    http.expectOne('/api/session/totp').flush(null, { status: 409, statusText: 'Conflict' });
    await settle(fixture);

    expect(host.querySelector('#kc-totp-secret')).toBeNull();
    expect(host.querySelector('kc-qr-code')).toBeNull();
    expect(textOf(host.querySelector('#kc-totp-error'))).not.toBe('');
    expect(document.activeElement).toBe(host.querySelector('#kc-totp-start'));
  });

  it('shows the step-up form when the API asks for a fresh sign-in, and the hint to repeat after it', async () => {
    await create(ON);
    await type('kc-totp-code', '111111');
    await click('kc-totp-renew');
    const renew = http.expectOne('/api/session/recovery-codes');
    expect(renew.request.body).toEqual({ currentCode: '111111' });
    renew.flush(null, { status: 403, statusText: 'Forbidden', headers: { 'X-Kc-Fresh-Sign-In': 'required' } });
    await settle(fixture);
    expect(host.querySelector('#kc-step-up')).not.toBeNull();
    expect(host.querySelector('#kc-step-up-code')).not.toBeNull();

    await type('kc-step-up-password', 'correct horse battery');
    await type('kc-step-up-code', '222222');
    await click('kc-step-up-submit');
    const stepUp = http.expectOne('/api/session/step-up');
    expect(stepUp.request.body).toEqual({ password: 'correct horse battery', code: '222222' });
    stepUp.flush(null, { status: 204, statusText: 'No Content' });
    await settle(fixture);

    expect(host.querySelector('#kc-step-up')).toBeNull();
    expect(textOf(host.querySelector('#kc-totp-error'))).toBe('Confirmed. Now run the action once more.');
  });

  it('explains the recovery restriction and never offers the step-up for it', async () => {
    await create(ON);
    await type('kc-totp-code', '111111');
    await click('kc-totp-renew');
    http
      .expectOne('/api/session/recovery-codes')
      .flush(null, { status: 403, statusText: 'Forbidden', headers: { 'X-Kc-Restricted': 'recovery', 'X-Kc-Fresh-Sign-In': 'required' } });
    await settle(fixture);

    expect(host.querySelector('#kc-step-up')).toBeNull();
    expect(textOf(host.querySelector('#kc-totp-error'))).toBe(
      'This session is restricted because you signed in with a recovery code. Sign in with your password and a code from your authenticator app instead. If the app is lost, ask the person who runs the server to reset the sign-in; you then set it up again.',
    );
  });

  describe('focus of an opened part', () => {
    it('goes to the code field of the started set-up and back to its button on cancel', async () => {
      await create(OFF);

      await click('kc-totp-start');
      http.expectOne('/api/session/totp/enrolment').flush(ENROLMENT);
      await settle(fixture);
      expect(document.activeElement).toBe(host.querySelector('#kc-totp-confirm-code'));
      await click('kc-totp-cancel');

      expect(document.activeElement).toBe(host.querySelector('#kc-totp-start'));
    });

    it('goes to the shown recovery codes and, once they are dismissed, to the first command of the new state', async () => {
      await create(ON);

      await click('kc-totp-renew');
      http.expectOne('/api/session/recovery-codes').flush({ recoveryCodes: ['AAAAA-BBBBB'] });
      http.expectOne(STATUS_URL).flush(ON);
      await settle(fixture);
      const codes = host.querySelector('kc-recovery-codes') as HTMLElement;
      expect(codes.contains(document.activeElement)).toBe(true);
      const buttons = codes.querySelectorAll('button');
      buttons[buttons.length - 1].click();
      await settle(fixture);

      expect(document.activeElement).toBe(host.querySelector('#kc-totp-renew'));
    });

    it('goes to the password field of a step-up that opens', async () => {
      await create(OFF);

      await click('kc-totp-start');
      http
        .expectOne('/api/session/totp/enrolment')
        .flush(null, { status: 403, statusText: 'Forbidden', headers: { 'X-Kc-Fresh-Sign-In': 'required' } });
      await settle(fixture);

      expect(document.activeElement).toBe(host.querySelector('#kc-step-up-password'));
    });
  });

  describe('focus after a step-up', () => {
    it('returns to the command that asked for the step-up once it is confirmed', async () => {
      await create(ON);
      await click('kc-totp-renew');
      http
        .expectOne('/api/session/recovery-codes')
        .flush(null, { status: 403, statusText: 'Forbidden', headers: { 'X-Kc-Fresh-Sign-In': 'required' } });
      await settle(fixture);

      await type('kc-step-up-password', 'secret');
      await type('kc-step-up-code', '111111');
      await click('kc-step-up-submit');
      http.expectOne('/api/session/step-up').flush(null);
      await settle(fixture);

      expect(document.activeElement).toBe(host.querySelector('#kc-totp-renew'));
    });
  });


  describe('unsaved input', () => {
    const unsaved = (): boolean => TestBed.inject(KcUnsavedInputService).hasUnsavedInput();
    const once = (): boolean => TestBed.inject(KcUnsavedInputService).hasOnceValue();

    it('reports the typed code, the secret of a set-up and the recovery codes until they are confirmed', async () => {
      await create(OFF);
      expect(unsaved()).toBe(false);
      await click('kc-totp-start');
      http.expectOne('/api/session/totp/enrolment').flush(ENROLMENT);
      await settle(fixture);
      expect(once()).toBe(true);

      await type('kc-totp-confirm-code', '123456');
      await click('kc-totp-confirm');
      http.expectOne('/api/session/totp').flush({ recoveryCodes: ['AAAAA-BBBBB'] });
      http.expectOne(STATUS_URL).flush(ON);
      http.expectNone(SESSION_URL);
      await settle(fixture);
      expect(once()).toBe(true);

      await click('kc-recovery-dismiss');
      http.expectOne(SESSION_URL).flush({ ...SIGNED_OUT, state: 'SignedIn', secondFactorRequired: true });
      await settle(fixture);
      expect(unsaved()).toBe(false);
    });

    it('reports a typed code as input', async () => {
      await create(ON);
      await type('kc-totp-code', '123');

      expect(unsaved()).toBe(true);
      expect(once()).toBe(false);
    });
  });

  it('reports a value shown once while new recovery codes are requested', async () => {
    await create(ON);
    const once = (): boolean => TestBed.inject(KcUnsavedInputService).hasOnceValue();
    await type('kc-totp-code', '123456');
    expect(once()).toBe(false);

    await click('kc-totp-renew');
    const renew = http.expectOne((request) => request.method === 'POST');
    expect(once()).toBe(true);

    renew.flush(null, { status: 400, statusText: 'Bad Request' });
    await settle(fixture);
    expect(once()).toBe(false);
  });
});
