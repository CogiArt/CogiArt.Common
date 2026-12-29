// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { NgbActiveModal } from '@ng-bootstrap/ng-bootstrap';
import { KC_API_BASE } from '../../core';
import { settle, textOf, typeInto } from '../../testing/dom.testing';
import { kcTestTranslation, useEnglish } from '../../testing/kc-translation.testing';
import { KC_OWN_PROOF_ACTIONS } from './kc-own-proof-actions.constants';
import { KcOwnProofDialogComponent } from './kc-own-proof-dialog.component';
import { KcOwnProofQuestion } from './kc-own-proof-question.interface';

describe('KcOwnProofDialogComponent', () => {
  let fixture: ComponentFixture<KcOwnProofDialogComponent>;
  let host: HTMLElement;
  let closed: unknown[];
  let http: HttpTestingController;
  let lateStatus: TestRequest;

  const create = async (question: Partial<KcOwnProofQuestion> = {}, enrolled: boolean | null | 'later' = true): Promise<void> => {
    closed = [];
    TestBed.configureTestingModule({
      providers: [
        kcTestTranslation(),
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: KC_API_BASE, useValue: '/api' },
        { provide: NgbActiveModal, useValue: { close: (value: unknown) => closed.push(value), dismiss: () => undefined } },
      ],
    });
    useEnglish();
    fixture = TestBed.createComponent(KcOwnProofDialogComponent);
    host = fixture.nativeElement as HTMLElement;
    document.body.appendChild(host);
    fixture.componentInstance.configure({ mode: 'confirm', action: null, errorKey: null, ...question });
    http = TestBed.inject(HttpTestingController);
    if ((question.mode ?? 'confirm') === 'confirm') {
      const status = http.expectOne('/api/session/second-factor');
      if (enrolled === 'later') lateStatus = status;
      else if (enrolled === null) status.flush(null, { status: 500, statusText: 'Error' });
      else status.flush({ totpEnabled: enrolled });
    } else {
      http.expectNone('/api/session/second-factor');
    }
    await settle(fixture);
  };

  afterEach(() => host.remove());

  const field = <T extends HTMLElement>(id: string): T => host.querySelector(`#${id}`) as T;
  const password = () => field<HTMLInputElement>('kc-own-proof-password');
  const submit = () => host.querySelector('form')!.dispatchEvent(new Event('submit'));

  it('says what a yes to another app opens, not that it counts for one action only', async () => {
    await create({ action: { ...KC_OWN_PROOF_ACTIONS.appFresh } });

    expect(host.textContent).not.toContain('one action');
    expect(host.querySelector('#kc-own-proof-action')?.textContent).toContain('15 minutes');
  });

  it.each([
    [1, true],
    [0, false],
  ])('says before a new password that %s passkeys stay', async (count, says) => {
    await create({ action: { ...KC_OWN_PROOF_ACTIONS.passwordChange } });
    http.expectOne('/api/session/passkeys').flush({ address: 'https://app.example.org', maxPasskeys: 20, items: Array.from({ length: count }, () => ({})) });
    await settle(fixture);

    expect(host.querySelector('#kc-own-proof-passkeys-stay') !== null).toBe(says);
    if (says) expect(textOf(host)).toContain('stay valid');
  });

  it('says nothing about passkeys where there are none to ask for, nor for another action', async () => {
    await create({ action: { ...KC_OWN_PROOF_ACTIONS.passwordChange } });
    http.expectOne('/api/session/passkeys').flush(null, { status: 404, statusText: 'Not Found' });
    await settle(fixture);

    expect(host.querySelector('#kc-own-proof-passkeys-stay')).toBeNull();
    host.remove();
    TestBed.resetTestingModule();
    await create({ action: { ...KC_OWN_PROOF_ACTIONS.recoveryCodes } });
    http.expectNone('/api/session/passkeys');
  });

  it('focuses the password and closes with both on Enter, keeping neither', async () => {
    await create();
    expect(document.activeElement).toBe(password());

    typeInto(password(), 'secret');
    typeInto(field<HTMLInputElement>('kc-own-proof-code'), ' 123456 ');
    await settle(fixture);
    submit();
    await settle(fixture);

    expect(closed).toEqual([{ password: 'secret', code: '123456' }]);
    expect(password().value).toBe('');
    expect(field<HTMLInputElement>('kc-own-proof-code').value).toBe('');
  });

  it('sends no code when the field is empty and nothing without a password', async () => {
    await create();
    submit();
    expect(closed).toEqual([]);

    typeInto(password(), 'secret');
    submit();

    expect(closed).toEqual([{ password: 'secret', code: undefined }]);
  });

  it('shows the code field but confirms nothing until the state of the authenticator is known', async () => {
    await create({}, 'later');
    typeInto(password(), 'secret');
    await settle(fixture);

    expect(field('kc-own-proof-code')).not.toBeNull();
    expect(field<HTMLButtonElement>('kc-own-proof-submit').disabled).toBe(true);
    submit();
    expect(closed).toEqual([]);

    lateStatus.flush({ totpEnabled: false });
    await settle(fixture);

    expect(field('kc-own-proof-code')).toBeNull();
    expect(field<HTMLButtonElement>('kc-own-proof-submit').disabled).toBe(false);
  });

  it('asks for no code while no authenticator is set up', async () => {
    await create({}, false);

    expect(field('kc-own-proof-code')).toBeNull();
    expect(textOf(host.querySelector('.modal-body p') as HTMLElement)).not.toContain('code');
  });

  it('asks for the code when the state of the authenticator cannot be read', async () => {
    await create({}, null);

    expect(field('kc-own-proof-code')).not.toBeNull();
  });

  it('names a pairing with the words of the button that started it', async () => {
    await create({ action: { ...KC_OWN_PROOF_ACTIONS.devicePair } });

    expect(textOf(field('kc-own-proof-submit'))).toBe('Connect TestClient');
  });

  it('shows the host on its own line, never in the text with the name', async () => {
    await create({ action: { ...KC_OWN_PROOF_ACTIONS.providerAdd, target: 'My AI', host: 'api.example.org' } });

    expect(textOf(field('kc-own-proof-host'))).toBe('api.example.org');
    expect(textOf(field('kc-own-proof-action'))).not.toContain('api.example.org');
  });

  it('names the action with its target on the button and links the error to the password', async () => {
    await create({ action: { ...KC_OWN_PROOF_ACTIONS.providerAdd, target: 'My AI (api.example.org)' }, errorKey: 'auth.proof.wrong' });

    expect(textOf(field('kc-own-proof-action'))).toContain('My AI (api.example.org)');
    expect(textOf(field('kc-own-proof-submit'))).toBe('Add provider');
    expect(password().getAttribute('aria-describedby')).toBe('kc-own-proof-error');
  });

  it('speaks of one minute in the singular', async () => {
    await create({ mode: 'locked', minutes: 1 });

    expect(field('kc-own-proof-locked-wait')!.textContent).toContain('about a minute');
  });

  it('says when it works again after too many wrong tries, and offers no other page', async () => {
    await create({ mode: 'locked', minutes: 3 });

    expect(field('kc-own-proof-locked-wait')!.textContent).toContain('3');
    expect(field('kc-own-proof-open-whole-page')).toBeNull();
  });

  it.each(['locked', 'no-authenticator'] as const)('only offers to close when %s', async (mode) => {
    await create({ mode });

    expect(password()).toBeNull();
    expect(field('kc-own-proof-submit')).toBeNull();
    expect(document.activeElement).toBe(field('kc-own-proof-cancel'));
  });
});
