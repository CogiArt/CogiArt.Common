// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpTestingController } from '@angular/common/http/testing';
import { Provider, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { NgbActiveModal } from '@ng-bootstrap/ng-bootstrap';
import { KcSessionEndService, KcUnsavedInputService } from '../../core';
import { settle, textOf, typeInto } from '../../testing/dom.testing';
import { KcOwnProofDialogComponent } from '../own-proof/kc-own-proof-dialog.component';
import { KcSetupCardComponent } from '../setup/kc-setup-card.component';
import { KcStepUpFormComponent } from '../step-up/kc-step-up-form.component';
import { KcTotpCardComponent } from '../totp/kc-totp-card.component';
import { configureAuthTest, SESSION_URL, SIGNED_OUT } from './auth-test-setup.testing';
import { SessionState } from './session-state.interface';
import { SessionStateService } from './session-state.service';

const STATUS_URL = '/api/session/second-factor';
const ENROLMENT_URL = '/api/session/totp/enrolment';
const OFF = { totpEnabled: false, totpEnrolledUtc: null, recoveryCodesLeft: 0, canDisable: false, replaceNeedsCurrentCode: false };
const ENROLMENT = { secret: 'JBSWY3DPEHPK3PXP', otpAuthUri: 'otpauth://totp/Test:owner?secret=JBSWY3DPEHPK3PXP', expiresUtc: 'x', enrolmentId: null };
const SIGNED_IN: SessionState = { ...SIGNED_OUT, state: 'SignedIn' };
const ENDS: [string, SessionState | null][] = [
  ['ended', SIGNED_OUT],
  ['gave way to a new set-up', { ...SIGNED_OUT, state: 'SetupRequired' }],
  ['is unknown after a sign-out', null],
];

describe('secret values when the session ends', () => {
  const state = signal<SessionState | null>(null);
  let http: HttpTestingController;
  let host: HTMLElement;

  // Any session service will do, also one of the app's own that never says "ended" on KcSessionEndService.
  const session = { provide: SessionStateService, useValue: { state, errorKey: signal(null) } };
  const value = (selector: string): string => (host.querySelector(selector) as HTMLInputElement).value;
  const type = (selector: string, text: string): void => typeInto(host.querySelector(selector) as HTMLInputElement, text);
  const leave = (): void => TestBed.inject(KcSessionEndService).leave();
  const unsaved = () => TestBed.inject(KcUnsavedInputService).state();

  beforeEach(() => state.set(SIGNED_IN));
  afterEach(() => TestBed.resetTestingModule());

  describe('in the authenticator card', () => {
    let fixture: ComponentFixture<KcTotpCardComponent>;

    const click = async (id: string): Promise<void> => {
      (host.querySelector(`#${id}`) as HTMLButtonElement).click();
      await settle(fixture);
    };
    const create = async (providers: Provider[] = [session]): Promise<void> => {
      http = configureAuthTest(KcTotpCardComponent, providers).http;
      fixture = TestBed.createComponent(KcTotpCardComponent);
      host = fixture.nativeElement as HTMLElement;
      await settle(fixture);
      http.expectOne(STATUS_URL).flush(OFF);
      await settle(fixture);
    };
    const started = async (providers?: Provider[]): Promise<void> => {
      await create(providers);
      await click('kc-totp-start');
      http.expectOne(ENROLMENT_URL).flush(ENROLMENT);
      await settle(fixture);
      type('#kc-totp-confirm-code', '123456');
      await settle(fixture);
    };

    it.each(ENDS)('an unconfirmed secret, its QR code and the typed code go when the session %s', async (_how, end) => {
      await started();
      expect(textOf(host)).toContain(ENROLMENT.secret);
      expect(unsaved()).toBe('once');

      state.set(end);
      await settle(fixture);

      expect(textOf(host)).not.toContain(ENROLMENT.secret);
      expect(host.querySelector('kc-qr-code')).toBeNull();
      expect(host.querySelector('#kc-totp-confirm-code')).toBeNull();
      expect(unsaved()).toBeNull();
    });

    it('the secret and the code go every time the person signs out, and nothing is sent', async () => {
      await started();
      for (let round = 0; round < 2; round++) {
        leave();
        await settle(fixture);
        expect(textOf(host)).not.toContain(ENROLMENT.secret);
        expect(unsaved()).toBeNull();
        http.verify();

        await click('kc-totp-start');
        http.expectOne(ENROLMENT_URL).flush(ENROLMENT);
        await settle(fixture);
        expect(unsaved()).toBe('once');
      }
      leave();
      expect(unsaved()).toBeNull();
    });

    it('new recovery codes stay when the person signs out', async () => {
      await started();
      await click('kc-totp-confirm');
      http.expectOne('/api/session/totp').flush({ recoveryCodes: ['AAAAA-BBBBB'] });
      await settle(fixture);
      leave();
      await settle(fixture);

      expect(textOf(host.querySelector('#kc-recovery-list'))).toBe('AAAAA-BBBBB');
      expect(unsaved()).toBe('once');
    });

    it('a secret that is answered after the end is not shown', async () => {
      await create();
      await click('kc-totp-start');
      state.set(SIGNED_OUT);
      await settle(fixture);
      http.expectOne(ENROLMENT_URL).flush(ENROLMENT);
      await settle(fixture);

      expect(textOf(host)).not.toContain(ENROLMENT.secret);
      expect(unsaved()).toBeNull();
    });

    it('a secret that is answered once the state is unknown is shown: the session still lives', async () => {
      await create();
      await click('kc-totp-start');
      state.set(null);
      await settle(fixture);
      http.expectOne(ENROLMENT_URL).flush(ENROLMENT);
      await settle(fixture);

      expect(textOf(host)).toContain(ENROLMENT.secret);
      expect(unsaved()).toBe('once');
    });

    it('a code typed once the state is unknown stays and is sent', async () => {
      await create();
      state.set(null);
      await settle(fixture);
      await click('kc-totp-start');
      http.expectOne(ENROLMENT_URL).flush(ENROLMENT);
      await settle(fixture);
      type('#kc-totp-confirm-code', '123456');
      await settle(fixture);
      expect(value('#kc-totp-confirm-code')).toBe('123456');
      await click('kc-totp-confirm');

      expect(http.expectOne('/api/session/totp').request.body).toMatchObject({ code: '123456' });
    });

    it('nothing goes while the session stays or was never known', async () => {
      state.set(null);
      await started();
      state.set({ ...SIGNED_IN, passkeysEnabled: true });
      await settle(fixture);

      expect(textOf(host)).toContain(ENROLMENT.secret);
      expect(value('#kc-totp-confirm-code')).toBe('123456');
    });

    describe('with the session service of the library', () => {
      const own = (): SessionStateService => TestBed.inject(SessionStateService);
      const signedIn = async (): Promise<void> => {
        await started([]);
        own().load().subscribe();
        http.expectOne(SESSION_URL).flush(SIGNED_IN);
        await settle(fixture);
      };

      it.each([
        ['the network fails', 0],
        ['the server has an error', 500],
      ])('a running set-up stays when the state cannot be read because %s', async (_why, status) => {
        await signedIn();

        own().load().subscribe();
        const read = http.expectOne(SESSION_URL);
        if (status === 0) read.error(new ProgressEvent('error'));
        else read.flush(null, { status, statusText: 'x' });
        await settle(fixture);

        expect(own().errorKey()).not.toBeNull();
        expect(textOf(host)).toContain(ENROLMENT.secret);
        expect(value('#kc-totp-confirm-code')).toBe('123456');
      });

      it('the secret goes with the sign-out itself, before the server answers', async () => {
        await signedIn();

        own().signOut().subscribe();
        await settle(fixture);

        http.expectOne((request) => request.method !== 'GET');
        expect(own().state()?.state).toBe('SignedIn');
        expect(textOf(host)).not.toContain(ENROLMENT.secret);
      });

      it('the secret goes when the state cannot be read after a sign-out', async () => {
        await signedIn();

        own().signOut().subscribe();
        http.expectOne((request) => request.method !== 'GET').flush(null);
        http.expectOne(SESSION_URL).error(new ProgressEvent('error'));
        await settle(fixture);

        expect(own().state()?.state).toBe('SignedOut');
        expect(textOf(host)).not.toContain(ENROLMENT.secret);
      });
    });

    it('new recovery codes stay: they are valid already and shown only once', async () => {
      await started();
      await click('kc-totp-confirm');
      state.set(SIGNED_OUT);
      await settle(fixture);
      http.expectOne('/api/session/totp').flush({ recoveryCodes: ['AAAAA-BBBBB'] });
      await settle(fixture);

      expect(textOf(host.querySelector('#kc-recovery-list'))).toBe('AAAAA-BBBBB');
      expect(unsaved()).toBe('once');
    });
  });

  const stepUpForm = async (): Promise<ComponentFixture<KcStepUpFormComponent>> => {
    http = configureAuthTest(KcStepUpFormComponent, [session]).http;
    const fixture = TestBed.createComponent(KcStepUpFormComponent);
    fixture.componentRef.setInput('needsCode', true);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
    return fixture;
  };
  const typeProof = async (fixture: ComponentFixture<unknown>): Promise<void> => {
    type('input[type="password"]', 'correct horse battery');
    type('input[name="one-time-code"]', '123456');
    await settle(fixture);
  };
  const close = vi.fn();
  const proofDialog = async (): Promise<ComponentFixture<KcOwnProofDialogComponent>> => {
    http = configureAuthTest(KcOwnProofDialogComponent, [session, { provide: NgbActiveModal, useValue: { close, dismiss: vi.fn() } }]).http;
    const fixture = TestBed.createComponent(KcOwnProofDialogComponent);
    host = fixture.nativeElement as HTMLElement;
    fixture.componentInstance.configure({ mode: 'confirm', action: null, errorKey: null });
    http.expectOne(STATUS_URL).flush({ totpEnabled: true });
    await settle(fixture);
    return fixture;
  };
  const turnsTo = async (fixture: ComponentFixture<unknown>, next: SessionState | null): Promise<void> => {
    state.set(next);
    await settle(fixture);
  };

  it('a password and a code typed into the step-up form once the state is unknown stay and are sent', async () => {
    const fixture = await stepUpForm();
    await turnsTo(fixture, null);
    await typeProof(fixture);
    expect(value('input[type="password"]')).toBe('correct horse battery');
    (host.querySelector('#kc-step-up-submit') as HTMLButtonElement).click();

    expect(http.expectOne('/api/session/step-up').request.body).toMatchObject({ password: 'correct horse battery', code: '123456' });
  });

  it('a password and a code typed into the proof dialog once the state is unknown stay and are handed on', async () => {
    close.mockClear();
    const fixture = await proofDialog();
    await turnsTo(fixture, null);
    await typeProof(fixture);
    (host.querySelector('#kc-own-proof-submit') as HTMLButtonElement).click();

    expect(close).toHaveBeenCalledExactlyOnceWith({ password: 'correct horse battery', code: '123456' });
  });

  it.each<[string, (SessionState | null)[]]>([
    ['is unknown a second time', [SIGNED_IN, null]],
    ['has ended after all', [SIGNED_OUT]],
  ])('what was typed while the state was unknown goes when it %s', async (_how, states) => {
    const fixture = await stepUpForm();
    await turnsTo(fixture, null);
    await typeProof(fixture);
    for (const next of states) await turnsTo(fixture, next);

    expect(value('input[type="password"]')).toBe('');
    expect(value('input[name="one-time-code"]')).toBe('');
  });

  it.each(ENDS)('the password and the code of the step-up form go when the session %s', async (_how, end) => {
    const fixture = await stepUpForm();
    await typeProof(fixture);

    state.set(end);
    await settle(fixture);

    expect(value('input[type="password"]')).toBe('');
    expect(value('input[name="one-time-code"]')).toBe('');
  });

  it.each(ENDS)('the password and the code of the proof dialog go when the session %s', async (_how, end) => {
    const fixture = await proofDialog();
    await typeProof(fixture);

    state.set(end);
    await settle(fixture);

    expect(value('#kc-own-proof-password')).toBe('');
    expect(value('#kc-own-proof-code')).toBe('');
  });

  it('the password and the code of the step-up form go when the person signs out', async () => {
    const fixture = await stepUpForm();
    await typeProof(fixture);
    leave();
    await settle(fixture);

    expect([value('input[type="password"]'), value('input[name="one-time-code"]')]).toEqual(['', '']);
  });

  it('the password and the code of the proof dialog go when the person signs out', async () => {
    const fixture = await proofDialog();
    await typeProof(fixture);
    leave();
    await settle(fixture);

    expect([value('#kc-own-proof-password'), value('#kc-own-proof-code')]).toEqual(['', '']);
  });

  it('what is typed for the first set-up stays, where nobody is signed in', async () => {
    state.set({ ...SIGNED_OUT, state: 'SetupRequired' });
    configureAuthTest(KcSetupCardComponent, [session]);
    const fixture = TestBed.createComponent(KcSetupCardComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
    type('input[type="password"]', 'correct horse battery');
    state.set({ ...SIGNED_OUT, state: 'SetupRequired' });
    await settle(fixture);

    expect(value('input[type="password"]')).toBe('correct horse battery');
  });
});
