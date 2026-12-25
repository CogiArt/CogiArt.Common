// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpTestingController } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { settle, textOf, typeInto } from '../../testing/dom.testing';
import { configureAuthTest, SESSION_URL, SIGNED_OUT } from '../shared/auth-test-setup.testing';
import { SessionStateService } from '../shared/session-state.service';
import { KcSetupCardComponent } from './kc-setup-card.component';
import { KcUnsavedInputService } from '../../core';

const SETUP_URL = '/api/session/setup';
const AUTHENTICATOR_URL = '/api/session/setup/authenticator';
const PASSWORD = 'correct horse battery';
const SERVER_SETUP = { ...SIGNED_OUT, state: 'SetupRequired', setupCodeRequired: true, secondFactorRequired: true, serverMode: true };
const ENROLMENT = {
  secret: 'JBSWY3DPEHPK3PXP',
  otpAuthUri: 'otpauth://totp/Test:owner?secret=JBSWY3DPEHPK3PXP',
  expiresUtc: '2026-12-18T10:10:00Z',
  enrolmentId: 'e1',
};
const CODES = ['AAAAA-BBBBB', 'CCCCC-DDDDD'];

describe('KcSetupCardComponent', () => {
  let fixture: ComponentFixture<KcSetupCardComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let done: number;

  const create = async (state: object): Promise<void> => {
    http = configureAuthTest(KcSetupCardComponent).http;
    TestBed.inject(SessionStateService).load().subscribe();
    http.expectOne(SESSION_URL).flush(state);
    fixture = TestBed.createComponent(KcSetupCardComponent);
    host = fixture.nativeElement as HTMLElement;
    done = 0;
    fixture.componentInstance.done.subscribe(() => done++);
    await settle(fixture);
  };
  const field = (id: string): HTMLInputElement => host.querySelector(`#${id}`) as HTMLInputElement;
  const click = async (id: string): Promise<void> => {
    (host.querySelector(`#${id}`) as HTMLButtonElement).click();
    await settle(fixture);
  };
  const type = async (id: string, value: string): Promise<void> => {
    typeInto(field(id), value);
    await settle(fixture);
  };

  it('hides the code that came with the link where the app asks for it, and shows it again after a refusal', async () => {
    history.replaceState(null, '', '/#code=LINK-CODE');
    await create(SERVER_SETUP);
    fixture.componentRef.setInput('hideLinkSetupCode', true);
    await settle(fixture);
    expect(field('kc-setup-code')).toBeNull();

    await click('kc-setup-start-authenticator');
    http.expectOne(() => true).flush(null, { status: 403, statusText: 'Forbidden' });
    await settle(fixture);

    expect(field('kc-setup-code')).not.toBeNull();
  });

  it('keeps the code field for a code that did not come with a link', async () => {
    await create(SERVER_SETUP);
    fixture.componentRef.setInput('hideLinkSetupCode', true);
    await settle(fixture);

    expect(field('kc-setup-code')).not.toBeNull();
  });

  afterEach(() => {
    http.verify();
    TestBed.resetTestingModule();
    history.replaceState(null, '', '/');
  });

  it('refuses a short password or two different ones before sending anything', async () => {
    await create({ ...SIGNED_OUT, state: 'SetupRequired' });
    await type('kc-setup-password', 'short');
    await type('kc-setup-repeat', 'short');
    await click('kc-setup-submit');
    expect(textOf(host.querySelector('#kc-setup-error'))).toBe('The password needs 12 to 128 characters.');

    await type('kc-setup-password', PASSWORD);
    await type('kc-setup-repeat', PASSWORD + 'x');
    await click('kc-setup-submit');
    expect(textOf(host.querySelector('#kc-setup-error'))).toBe('The two passwords do not match.');
  });

  it('takes the setup code from the link, sets up with an authenticator and shows the recovery codes before it loads the state', async () => {
    history.replaceState(null, '', '/#code=LINK-CODE');
    await create(SERVER_SETUP);
    expect(field('kc-setup-code').value).toBe('LINK-CODE');
    expect(location.hash).toBe('');

    await click('kc-setup-start-authenticator');
    const start = http.expectOne(AUTHENTICATOR_URL);
    expect(start.request.body).toEqual({ setupCode: 'LINK-CODE' });
    start.flush(ENROLMENT);
    await settle(fixture);
    expect(host.querySelectorAll('rect.qr-dark').length).toBeGreaterThan(0);
    expect(textOf(host.querySelector('#kc-setup-secret'))).toBe(ENROLMENT.secret);

    await type('kc-setup-password', PASSWORD);
    await type('kc-setup-repeat', PASSWORD);
    await type('kc-setup-totp', '654321');
    await click('kc-setup-submit');
    const setup = http.expectOne(SETUP_URL);
    expect(setup.request.body).toEqual({ password: PASSWORD, setupCode: 'LINK-CODE', enrolmentId: 'e1', code: '654321' });
    setup.flush({ recoveryCodes: CODES });
    await settle(fixture);
    expect(textOf(host.querySelector('#kc-recovery-list'))).toContain('AAAAA-BBBBB');
    http.expectNone(SESSION_URL);
    expect(done).toBe(0);

    await click('kc-recovery-dismiss');
    http.expectOne(SESSION_URL).flush({ ...SERVER_SETUP, state: 'SignedIn' });
    await settle(fixture);
    expect(done).toBe(1);
    expect(host.querySelector('#kc-recovery-list')).toBeNull();
  });


  it('warns of a lost phone at the QR code, before the code of the authenticator app', async () => {
    await create(SERVER_SETUP);
    await type('kc-setup-code', 'CODE');
    await click('kc-setup-start-authenticator');
    http.expectOne(AUTHENTICATOR_URL).flush({ ...ENROLMENT, ownProof: true });
    await settle(fixture);

    const code = field('kc-setup-totp');
    const hint = host.querySelector('#kc-setup-lost-phone') as HTMLElement;
    expect((host.querySelector('kc-qr-code') as HTMLElement).nextElementSibling).toBe(hint);
    expect(hint.compareDocumentPosition(code) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
  });

  describe('unsaved input', () => {
    const unsaved = (): boolean => TestBed.inject(KcUnsavedInputService).hasUnsavedInput();
    const once = (): boolean => TestBed.inject(KcUnsavedInputService).hasOnceValue();

    it('does not report the code from the setup link, only one that was changed by typing', async () => {
      history.replaceState(null, '', '/#code=LINK-CODE');
      await create(SERVER_SETUP);
      expect(unsaved()).toBe(false);

      await type('kc-setup-code', 'OTHER-CODE');
      expect(unsaved()).toBe(true);
      await type('kc-setup-code', '');
      expect(unsaved()).toBe(false);
    });

    it('reports a typed password, then the recovery codes, and nothing once they are confirmed', async () => {
      await create({ ...SIGNED_OUT, state: 'SetupRequired' });
      expect(unsaved()).toBe(false);
      await type('kc-setup-password', PASSWORD);
      expect(unsaved()).toBe(true);
      expect(once()).toBe(false);

      await type('kc-setup-repeat', PASSWORD);
      await click('kc-setup-submit');
      http.expectOne(SETUP_URL).flush({ recoveryCodes: ['AAAAA-BBBBB'] });
      await settle(fixture);
      expect(once()).toBe(true);

      let atDone: boolean | null = null;
      fixture.componentInstance.done.subscribe(() => (atDone = unsaved()));
      await click('kc-recovery-dismiss');
      http.expectOne(SESSION_URL).flush({ ...SIGNED_OUT, state: 'SignedIn' });
      await settle(fixture);
      expect(atDone).toBe(false);
    });
  });
});
