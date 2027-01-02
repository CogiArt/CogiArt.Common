// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { KC_OWN_PROOF_ACTION } from '../../auth/own-proof/kc-own-proof-action.token';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { NgbModal, NgbModalRef } from '@ng-bootstrap/ng-bootstrap';
import type { Mock } from 'vitest';
import { settle, textOf } from '../../testing/dom.testing';
import { kcTestConfig } from '../../testing/kc-test-config.testing';
import { kcTestTranslation, useEnglish } from '../../testing/kc-translation.testing';
import { KcAppLinkClientsCardComponent } from './kc-app-link-clients-card.component';
import { KcUnsavedInputService } from '../../core';

const CLIENTS_URL = '/api/app-link/clients';
const CODES_URL = '/api/app-link/codes';
const CODE = 'kc1.THE-ONE-TIME-CODE-0123456789';
const ACTIVE = { id: 'a1', label: 'Writer', state: 'Active', createdUtc: '2026-12-01T10:00:00Z', codeExpiresUtc: null, lastUsedUtc: '2026-12-02T10:00:00Z', revokedUtc: null };
const WAITING = { ...ACTIVE, id: 'w1', label: '', state: 0, codeExpiresUtc: '2026-12-02T10:10:00Z', lastUsedUtc: null };
const REVOKED = { ...ACTIVE, id: 'r1', label: 'Old', state: 2, revokedUtc: '2026-12-02T11:00:00Z' };
const OFFERED = ['profile', 'speech'];
const list = (clients: unknown[] = [ACTIVE], extra: Record<string, unknown> = {}) =>
  ({ locked: false, linked: false, clients, offeredSharedSections: OFFERED, ...extra });
const SHARED_URL = `${CLIENTS_URL}/a1/shared-settings`;
const SIGN_IN_URL = `${CLIENTS_URL}/a1/sign-in`;
const offering = (clients: unknown[] = [ACTIVE]) => list(clients, { offersSignIn: true });

import { KC_FRAME_OUTSIDE } from '../../frame/outside/kc-frame-outside.token';

describe('KcAppLinkClientsCardComponent', () => {
  let fixture: ComponentFixture<KcAppLinkClientsCardComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let notifier: { error: Mock<(textKey: string) => void>; success: Mock<(textKey: string) => void> };

  const create = async (answer: unknown = list()): Promise<void> => {
    notifier = { error: vi.fn<(textKey: string) => void>(), success: vi.fn<(textKey: string) => void>() };
    TestBed.configureTestingModule({
      imports: [KcAppLinkClientsCardComponent],
      providers: [provideHttpClient(), provideHttpClientTesting(), kcTestConfig({ notifier }), kcTestTranslation()],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(KcAppLinkClientsCardComponent);
    host = fixture.nativeElement as HTMLElement;
    fixture.detectChanges();
    http.expectOne(CLIENTS_URL).flush(answer as object);
    await settle(fixture);
  };

  const byId = <T extends HTMLElement>(id: string): T => host.querySelector('#' + id) as T;
  const click = async (element: HTMLElement): Promise<void> => {
    element.click();
    await settle(fixture);
  };
  const createCode = async (): Promise<void> => {
    await click(byId('kc-app-link-create'));
    const post = http.expectOne(CODES_URL);
    expect(post.request.body).toEqual({ sections: ['ai-providers', ...OFFERED] });
    post.flush({ id: 'w1', code: CODE, expiresUtc: '2026-12-02T10:10:00Z' });
    await settle(fixture);
    http.expectOne(CLIENTS_URL).flush(list([WAITING, ACTIVE]));
    await settle(fixture);
  };
  const mockModal = (result: Promise<unknown>) => {
    const configure = vi.fn();
    vi.spyOn(TestBed.inject(NgbModal), 'open').mockReturnValue({ componentInstance: { configure }, result, dismiss: vi.fn() } as unknown as NgbModalRef);
    return configure;
  };

  afterEach(() => {
    vi.useRealTimers();
    http.verify();
    TestBed.resetTestingModule();
  });

  const CHOICES = [{ kind: 'planner-app', name: 'Planner' }];

  it('sends the app the code is for only when the owner names one, and not with the next code', async () => {
    await create(list([ACTIVE], { appChoices: CHOICES }));
    const select = byId<HTMLSelectElement>('kc-app-link-app-kind');
    expect(select.value).toBe('');
    expect(textOf(byId('kc-app-link-app-kind-hint'))).toBe('Without it, the connection gets nothing from “About me”.');
    select.value = 'planner-app';
    select.dispatchEvent(new Event('change'));
    await settle(fixture);
    expect(textOf(byId('kc-app-link-app-kind-hint'))).toBe('This connection gets the “About me” details meant for Planner.');

    await click(byId('kc-app-link-create'));
    const post = http.expectOne(CODES_URL);
    expect(post.request.body).toEqual({ sections: ['ai-providers', ...OFFERED], appKind: 'planner-app' });
    expect(post.request.context.get(KC_OWN_PROOF_ACTION)).toMatchObject({ text: 'auth.proof.action.app-code-about-me', target: 'Planner' });
    post.flush({ id: 'w1', code: CODE, expiresUtc: '2026-12-02T10:10:00Z', aboutMeApp: 'Planner' });
    await settle(fixture);
    http.expectOne(CLIENTS_URL).flush(list([WAITING, { ...ACTIVE, aboutMeApp: 'Planner' }], { appChoices: CHOICES }));
    await settle(fixture);
    expect(textOf(byId('kc-app-link-code-about-me'))).toBe('Gets “About me” details as Planner');
    expect(textOf(host.querySelector('.client-about-me'))).toBe('Gets “About me” details as Planner');
    expect(byId<HTMLSelectElement>('kc-app-link-app-kind').value).toBe('');
  });

  it('offers no choice of the app inside a frame', async () => {
    await create(list([ACTIVE], { appChoices: CHOICES }));
    fixture.componentRef.setInput('windowAt', 'https://house.example');
    await settle(fixture);

    expect(byId('kc-app-link-app-kind')).toBeNull();
  });

  it('shares only the AI providers when the shared settings are unticked', async () => {
    await create();
    const box = byId<HTMLInputElement>('kc-app-link-share-settings');
    expect(box.checked).toBe(true);

    await click(box);
    await click(byId('kc-app-link-create'));

    const post = http.expectOne(CODES_URL);
    expect(post.request.body).toEqual({ sections: ['ai-providers'] });
    post.flush({ id: 'w1', code: CODE, expiresUtc: '2026-12-02T10:10:00Z' });
    http.expectOne(CLIENTS_URL).flush(list([WAITING]));
  });

  it('shows per connection whether it has the shared settings, and none for a revoked one', async () => {
    await create(list([{ ...ACTIVE, sharedSections: OFFERED }, { ...WAITING, sharedSections: ['profile'] }, REVOKED]));

    const boxes = [...host.querySelectorAll<HTMLInputElement>('.client-shares')];

    expect(boxes.map((box) => [box.checked, box.indeterminate])).toEqual([[true, false], [false, true]]);
  });

  it('with the own proof sends the sign-in right with the code and lists every right of it', async () => {
    await create(list([ACTIVE], { offersSignIn: true, ownProof: true }));
    http.expectOne(SIGN_IN_URL).flush({ allowed: false });
    await settle(fixture);
    expect(byId('kc-app-link-rights-note')).not.toBeNull();
    expect(byId('kc-app-link-sign-in-hint')).not.toBeNull();

    await click(byId('kc-app-link-sign-in'));
    await click(byId('kc-app-link-create'));
    const post = http.expectOne(CODES_URL);
    expect(post.request.body).toEqual({ sections: ['ai-providers', ...OFFERED], signIn: true });
    post.flush({ id: 'w1', code: CODE, expiresUtc: '2026-12-02T10:10:00Z', rights: ['ai-providers', 'profile', 'sign-in'] });
    await settle(fixture);
    http.expectOne(CLIENTS_URL).flush(list([WAITING]));
    await settle(fixture);

    const rights = [...host.querySelectorAll('#kc-app-link-code-rights li')].map((line) => line.textContent?.trim());
    expect(rights).toEqual(['Read the AI providers and their keys', 'Read name and picture', 'Sign you in to the other app']);
  });

  const shareLabel = (): string => (host.querySelector('label[for="kc-app-link-share-settings"]')?.textContent ?? '').replace(/\s+/g, ' ').trim();

  it('names exactly the parts the source offers, with the word list note on names', async () => {
    await create(list([ACTIVE], { offeredSharedSections: ['profile', 'speech', 'speech-glossary'] }));

    expect(shareLabel()).toBe('Share the common settings too: name and picture, speech input, word list (may contain names of people)');
    expect(byId('kc-app-link-share-cloud')).not.toBeNull();
  });

  it('does not name name and picture for a source without a profile', async () => {
    await create(list([ACTIVE], { offeredSharedSections: ['speech', 'speech-glossary'] }));

    expect(shareLabel()).toBe('Share the common settings too: speech input, word list (may contain names of people)');
  });

  it('names a single part alone and says nothing of cloud services without speech input', async () => {
    await create(list([ACTIVE], { offeredSharedSections: ['profile'] }));

    expect(shareLabel()).toBe('Share the common settings too: name and picture');
    expect(byId('kc-app-link-share-cloud')).toBeNull();
  });

  it('has no tick when the source offers no part, and then asks for the providers only', async () => {
    await create(list([ACTIVE], { offeredSharedSections: [] }));

    expect(byId('kc-app-link-share-settings')).toBeNull();
    await click(byId('kc-app-link-create'));
    const post = http.expectOne(CODES_URL);
    expect(post.request.body).toEqual({ sections: ['ai-providers'] });
    post.flush({ id: 'w1', code: CODE, expiresUtc: '2026-12-02T10:10:00Z' });
    http.expectOne(CLIENTS_URL).flush(list([WAITING], { offeredSharedSections: [] }));
  });

  it('offers no tick when the app shares nothing but the providers', async () => {
    await create(list([ACTIVE], { offeredSharedSections: [] }));

    expect(host.querySelector('.client-shares')).toBeNull();
  });

  it('adds the shared settings to an existing connection and reads the list again', async () => {
    await create(list([ACTIVE]));

    await click(host.querySelector('.client-shares') as HTMLInputElement);
    http.expectOne({ method: 'POST', url: SHARED_URL }).flush(null);
    await settle(fixture);
    http.expectOne(CLIENTS_URL).flush(list([{ ...ACTIVE, sharedSections: OFFERED }]));
    await settle(fixture);

    expect((host.querySelector('.client-shares') as HTMLInputElement).checked).toBe(true);
  });

  it('takes the shared settings away', async () => {
    await create(list([{ ...ACTIVE, sharedSections: OFFERED }]));

    await click(host.querySelector('.client-shares') as HTMLInputElement);

    http.expectOne({ method: 'DELETE', url: SHARED_URL }).flush(null);
    await settle(fixture);
    http.expectOne(CLIENTS_URL).flush(list([ACTIVE]));
    await settle(fixture);
    expect((host.querySelector('.client-shares') as HTMLInputElement).checked).toBe(false);
  });

  it('leaves the tick as it was and asks for a fresh sign-in when that is needed', async () => {
    await create(list([ACTIVE]));

    await click(host.querySelector('.client-shares') as HTMLInputElement);
    http.expectOne(SHARED_URL).flush(null, { status: 403, statusText: 'Forbidden', headers: { 'X-Kc-Fresh-Sign-In': 'required' } });
    await settle(fixture);
    http.expectOne(CLIENTS_URL).flush(list([ACTIVE]));
    http.expectOne('/api/session/second-factor').flush({ totpEnabled: false });
    await settle(fixture);

    expect((host.querySelector('.client-shares') as HTMLInputElement).checked).toBe(false);
    expect(textOf(byId('kc-app-link-clients-error'))).not.toBe('');
  });

  describe('details only for replacing', () => {
    const MASKING_URL = `${CLIENTS_URL}/a1/masking`;
    const listed = (masks?: boolean) => list([{ ...ACTIVE, maskKinds: ['lastName', 'street'], ...(masks ? { masks } : {}) }]);
    const tick = () => host.querySelector<HTMLInputElement>('.client-masking');

    it('offers no tick for an app that is listed for none', async () => {
      await create();
      expect(tick()).toBeNull();
    });

    it('is off until the owner sets it, names the fields and gives it on the click', async () => {
      await create(listed());
      expect(tick()?.checked).toBe(false);
      expect(textOf(byId('kc-app-link-masks-hint-a1'))).toContain('Last name and Street and house number');

      await click(tick()!);
      const post = http.expectOne(MASKING_URL);
      expect(post.request.method).toBe('POST');
      expect([...post.request.body.kinds].sort()).toEqual(['lastName', 'street']);
      post.flush(null);
      await settle(fixture);
      http.expectOne(CLIENTS_URL).flush(listed(true));
      await settle(fixture);
      expect(tick()?.checked).toBe(true);
    });

    it('names a field an update added apart from the allowed ones', async () => {
      await create(list([{ ...ACTIVE, maskKinds: ['lastName', 'street'], masks: true, unconfirmedMaskKinds: ['street'] }]));
      expect(tick()?.checked).toBe(true);
      expect(textOf(byId('kc-app-link-masks-hint-a1'))).not.toContain('Street and house number');
      expect(textOf(host.querySelector<HTMLElement>('.client-masking-new')!)).toContain('Street and house number');
    });

    it('takes it away again', async () => {
      await create(listed(true));
      await click(tick()!);
      const taken = http.expectOne(MASKING_URL);
      expect(taken.request.method).toBe('DELETE');
      taken.flush(null);
      await settle(fixture);
      http.expectOne(CLIENTS_URL).flush(listed());
      await settle(fixture);
      expect(tick()?.checked).toBe(false);
    });

    it('says that the list changed and loads the new one', async () => {
      await create(listed());
      await click(tick()!);
      http.expectOne(MASKING_URL).flush({ title: 'appLinkMaskKindsChanged' }, { status: 409, statusText: 'Conflict' });
      await settle(fixture);
      http.expectOne(CLIENTS_URL).flush(list([{ ...ACTIVE, maskKinds: ['lastName', 'street', 'phone'] }]));
      await settle(fixture);
      expect(tick()?.checked).toBe(false);
      expect(textOf(byId('kc-app-link-clients-error'))).toContain('The list has changed');
      expect(textOf(byId('kc-app-link-masks-hint-a1'))).toContain('Phone');
    });

    it('leaves the tick off when giving it was refused', async () => {
      await create(listed());
      await click(tick()!);
      http.expectOne(MASKING_URL).flush(null, { status: 404, statusText: 'Not Found' });
      await settle(fixture);
      http.expectOne(CLIENTS_URL).flush(listed());
      await settle(fixture);
      expect(tick()?.checked).toBe(false);
    });
  });

  describe('shared sign-in', () => {
    const tick = () => host.querySelector<HTMLInputElement>('.client-sign-in');
    const answer = async (allowed: unknown): Promise<void> => {
      http.expectOne({ method: 'GET', url: SIGN_IN_URL }).flush({ allowed });
      await settle(fixture);
    };
    const reload = async (allowed: boolean): Promise<void> => {
      http.expectOne(CLIENTS_URL).flush(offering());
      await settle(fixture);
      await answer(allowed);
    };

    it('shows nothing of it when the source does not offer it', async () => {
      await create(list([ACTIVE]));

      expect(tick()).toBeNull();
      expect(byId('kc-app-link-sign-in')).toBeNull();
    });

    it('shows the state of each connection, and no tick without a clear answer', async () => {
      await create(offering([ACTIVE, REVOKED]));
      await answer(true);

      expect(tick()!.checked).toBe(true);
      expect(host.querySelectorAll('.client-sign-in')).toHaveLength(1);
      expect(textOf(host.querySelector('.client-rights') as HTMLElement)).toContain('signed out');
    });

    it('hides the tick when the answer cannot be read', async () => {
      await create(offering());
      await answer('yes');

      expect(tick()).toBeNull();
    });

    it('gives the right with a PUT and takes it away with a DELETE', async () => {
      await create(offering());
      await answer(false);

      await click(tick()!);
      http.expectOne({ method: 'PUT', url: SIGN_IN_URL }).flush(null);
      await settle(fixture);
      await reload(true);
      expect(tick()!.checked).toBe(true);

      await click(tick()!);
      http.expectOne({ method: 'DELETE', url: SIGN_IN_URL }).flush(null);
      await settle(fixture);
      await reload(false);
      expect(tick()!.checked).toBe(false);
    });

    it('leaves the tick as it was and asks for a fresh sign-in when that is needed', async () => {
      await create(offering());
      await answer(false);

      await click(tick()!);
      http.expectOne({ method: 'PUT', url: SIGN_IN_URL })
        .flush(null, { status: 403, statusText: 'Forbidden', headers: { 'X-Kc-Fresh-Sign-In': 'required' } });
      await settle(fixture);
      http.expectOne('/api/session/second-factor').flush({ totpEnabled: false });
      await reload(false);

      expect(tick()!.checked).toBe(false);
    });

    it('is not ticked for a new code and then sends no right', async () => {
      await create(offering([]));
      expect(byId<HTMLInputElement>('kc-app-link-sign-in').checked).toBe(false);

      await click(byId('kc-app-link-create'));
      http.expectOne(CODES_URL).flush({ id: 'a1', code: CODE, expiresUtc: '2026-12-02T10:10:00Z' });
      await settle(fixture);
      http.expectOne(CLIENTS_URL).flush(offering([{ ...WAITING, id: 'a1' }]));
      await settle(fixture);
      await answer(false);
    });

    it('gives the right once the code is created, never as a section of the code', async () => {
      await create(offering([]));
      await click(byId('kc-app-link-sign-in'));
      await click(byId('kc-app-link-create'));
      const post = http.expectOne(CODES_URL);
      expect(post.request.body).toEqual({ sections: ['ai-providers', ...OFFERED] });
      post.flush({ id: 'a1', code: CODE, expiresUtc: '2026-12-02T10:10:00Z' });
      await settle(fixture);

      http.expectOne({ method: 'PUT', url: SIGN_IN_URL }).flush(null);
      await settle(fixture);
      http.expectOne(CLIENTS_URL).flush(offering([{ ...WAITING, id: 'a1' }]));
      await settle(fixture);
      await answer(true);

      expect(byId<HTMLInputElement>('kc-app-link-code').value).toBe(CODE);
      expect(byId<HTMLInputElement>('kc-app-link-sign-in').checked).toBe(false);
      expect(textOf(byId('kc-app-link-clients-error'))).toBe('');
    });

    it('keeps the code and says that the right is not on when giving it fails', async () => {
      await create(offering([]));
      await click(byId('kc-app-link-sign-in'));
      await click(byId('kc-app-link-create'));
      http.expectOne(CODES_URL).flush({ id: 'a1', code: CODE, expiresUtc: '2026-12-02T10:10:00Z' });
      await settle(fixture);

      http.expectOne(SIGN_IN_URL).flush(null, { status: 500, statusText: 'Server Error' });
      await settle(fixture);
      http.expectOne(CLIENTS_URL).flush(offering([{ ...WAITING, id: 'a1' }]));
      await settle(fixture);
      await answer(false);

      expect(byId<HTMLInputElement>('kc-app-link-code').value).toBe(CODE);
      expect(textOf(byId('kc-app-link-clients-error'))).toContain('not on');
    });
  });

  it('lists the connected apps by their name from the data, the waiting code and the disconnected ones without a button', async () => {
    await create(list([WAITING, ACTIVE, REVOKED]));

    const text = textOf(host);
    expect(text).toContain('Writer');
    expect(text).toContain('Old');
    expect(text).toContain('Waiting for an app');
    expect(host.querySelectorAll('.client-row').length).toBe(3);
    expect(host.querySelectorAll('.client-revoke').length).toBe(2);
    expect(host.querySelectorAll('.client-row')[2].querySelector('.client-revoke')).toBeNull();
  });

  it('shows the new code once in a read-only field and drops it on dismiss', async () => {
    await create();
    await createCode();

    const field = byId<HTMLInputElement>('kc-app-link-code');
    expect(field.value).toBe(CODE);
    expect(field.readOnly).toBe(true);
    await click(byId('kc-app-link-dismiss'));

    expect(byId('kc-app-link-code')).toBeNull();
    expect(host.innerHTML).not.toContain(CODE);
  });

  it('forgets the code after its ten minutes', async () => {
    await create();
    vi.useFakeTimers();
    byId('kc-app-link-create').click();
    http.expectOne(CODES_URL).flush({ id: 'w1', code: CODE, expiresUtc: '2026-12-02T10:10:00Z' });
    http.expectOne(CLIENTS_URL).flush(list([WAITING]));
    fixture.detectChanges();
    expect(byId('kc-app-link-code')).not.toBeNull();

    vi.advanceTimersByTime(10 * 60 * 1000);
    fixture.detectChanges();

    expect(byId('kc-app-link-code')).toBeNull();
  });

  it('forgets the code once the list shows that an app used it', async () => {
    await create();
    await createCode();

    await click(byId('kc-app-link-reload'));
    http.expectOne(CLIENTS_URL).flush(list([{ ...ACTIVE, id: 'w1' }]));
    await settle(fixture);

    expect(byId('kc-app-link-code')).toBeNull();
  });

  it('copies the code on request only', async () => {
    const writeText = vi.fn<(text: string) => Promise<void>>().mockResolvedValue(undefined);
    Object.defineProperty(navigator, 'clipboard', { value: { writeText }, configurable: true });
    await create();
    await createCode();
    expect(writeText).not.toHaveBeenCalled();

    await click(byId('kc-app-link-copy'));

    expect(writeText).toHaveBeenCalledWith(CODE);
  });

  it.each([
    [{ locked: true }, 'locked'],
    [{ linked: true }, 'itself linked'],
  ])('offers no code and says why (%o)', async (extra, words) => {
    await create(list([], extra));

    expect(byId<HTMLButtonElement>('kc-app-link-create').disabled).toBe(true);
    expect(textOf(host)).toContain(words);
  });

  it('revokes only after a confirmation that names the key replacement for a lost PC', async () => {
    await create();
    const configure = mockModal(Promise.resolve(true));

    await click(host.querySelector('.client-revoke') as HTMLElement);

    const options = configure.mock.calls[0][0] as { messageKey: string; messageParams: Record<string, string> };
    expect(options.messageKey).toBe('app-link.clients.revoke-message');
    expect(options.messageParams).toEqual({ name: 'Writer' });
    http.expectOne({ method: 'DELETE', url: CLIENTS_URL + '/a1' }).flush(null, { status: 204, statusText: 'No Content' });
    await settle(fixture);
    http.expectOne(CLIENTS_URL).flush(list([]));
    expect(notifier.success).toHaveBeenCalledWith('app-link.clients.revoked');
  });

  it('moves the focus to the card heading once a revoke is confirmed, never onto a destructive button', async () => {
    await create();
    mockModal(Promise.resolve(true));
    const revoke = host.querySelector('.client-revoke') as HTMLElement;

    revoke.focus();
    await click(revoke);
    expect(document.activeElement).toBe(byId('kc-app-link-clients-title'));
    http.expectOne({ method: 'DELETE', url: CLIENTS_URL + '/a1' }).flush(null, { status: 204, statusText: 'No Content' });
    await settle(fixture);
    http.expectOne(CLIENTS_URL).flush(list([]));
    await settle(fixture);

    expect(document.activeElement).toBe(byId('kc-app-link-clients-title'));
  });

  it('says that the other PC keeps the keys when the revocation cannot reach it', async () => {
    await create(list([{ ...ACTIVE, revocationDeliverable: false }]));
    const configure = mockModal(Promise.resolve(true));

    await click(host.querySelector('.client-revoke') as HTMLElement);

    expect((configure.mock.calls[0][0] as { messageKey: string }).messageKey).toBe('app-link.clients.revoke-undeliverable-message');
    http.expectOne({ method: 'DELETE', url: CLIENTS_URL + '/a1' }).flush(null, { status: 204, statusText: 'No Content' });
    await settle(fixture);
    http.expectOne(CLIENTS_URL).flush(list([]));
    await settle(fixture);
    expect(textOf(byId('kc-app-link-keys-kept'))).toContain('Writer keeps the keys');
    expect(textOf(byId('kc-app-link-keys-kept'))).toContain('Replace them at the providers');
  });

  it('gives no such notice for a revocation that arrives', async () => {
    await create();
    mockModal(Promise.resolve(true));

    await click(host.querySelector('.client-revoke') as HTMLElement);
    http.expectOne({ method: 'DELETE', url: CLIENTS_URL + '/a1' }).flush(null, { status: 204, statusText: 'No Content' });
    await settle(fixture);
    http.expectOne(CLIENTS_URL).flush(list([]));
    await settle(fixture);

    expect(byId('kc-app-link-keys-kept')).toBeNull();
  });

  it('cancels a waiting code with a text of its own and drops the shown code', async () => {
    await create();
    await createCode();
    const configure = mockModal(Promise.resolve(true));

    await click(host.querySelector('.client-revoke') as HTMLElement);

    expect((configure.mock.calls[0][0] as { messageKey: string }).messageKey).toBe('app-link.clients.cancel-code-message');
    http.expectOne({ method: 'DELETE', url: CLIENTS_URL + '/w1' }).flush(null, { status: 204, statusText: 'No Content' });
    await settle(fixture);
    http.expectOne(CLIENTS_URL).flush(list([ACTIVE]));
    await settle(fixture);
    expect(byId('kc-app-link-code')).toBeNull();
  });

  it('sends nothing when the confirmation is dismissed', async () => {
    await create();
    mockModal(Promise.reject(new Error('dismissed')));

    await click(host.querySelector('.client-revoke') as HTMLElement);

    http.expectNone({ method: 'DELETE', url: CLIENTS_URL + '/a1' });
  });

  it('shows the text of a refused code by its problem title', async () => {
    await create();
    await click(byId('kc-app-link-create'));

    http.expectOne(CODES_URL).flush({ title: 'appLinkIsLinked' }, { status: 409, statusText: 'Conflict' });
    await settle(fixture);
    http.expectOne(CLIENTS_URL).flush(list());
    await settle(fixture);

    expect(textOf(byId('kc-app-link-clients-error'))).toContain('itself linked');
  });

  it('asks to disconnect the older of two connected apps with the same name, and does nothing by itself', async () => {
    const older = { ...ACTIVE, id: 'a0', createdUtc: '2026-11-01T10:00:00Z' };
    await create(list([ACTIVE, older, { ...REVOKED, label: 'Writer' }]));

    const rows = Array.from(host.querySelectorAll('.client-row'));
    expect(rows.map((row) => row.querySelector('.older-entry') !== null)).toEqual([false, true, false]);
    expect(textOf(rows[1])).toContain('Older entry');
  });

  it('shows when each connected app was last seen', async () => {
    await create(list([ACTIVE]));

    expect(textOf(host)).toContain('Last seen');
  });

  it('forgets the code when its row is gone from the list', async () => {
    await create(list([]));
    await createCode();

    await click(byId('kc-app-link-reload'));
    http.expectOne(CLIENTS_URL).flush(list([ACTIVE]));
    await settle(fixture);

    expect(byId('kc-app-link-code')).toBeNull();
  });

  it('offers the step-up form when creating a code asks for a fresh sign-in', async () => {
    await create(list([]));
    await click(byId('kc-app-link-create'));
    http.expectOne(CODES_URL).flush(null, { status: 403, statusText: 'Forbidden', headers: { 'X-Kc-Fresh-Sign-In': 'required' } });
    await settle(fixture);
    http.expectOne(CLIENTS_URL).flush(list([]));
    http.expectOne('/api/session/second-factor').flush({ totpEnabled: false });
    await settle(fixture);

    expect(byId('kc-step-up')).not.toBeNull();
  });

  it('does not count entries without a name as the same app', async () => {
    await create(list([{ ...ACTIVE, label: '' }, { ...ACTIVE, id: 'a0', label: '', createdUtc: '2026-11-01T10:00:00Z' }]));

    expect(host.querySelector('.older-entry')).toBeNull();
  });

  describe('focus of an opened part', () => {
    it('goes to the shown code and back to the create button once it is dismissed', async () => {
      await create();
      await createCode();
      expect(document.activeElement).toBe(byId('kc-app-link-code'));

      await click(byId('kc-app-link-dismiss'));

      expect(document.activeElement).toBe(byId('kc-app-link-create'));
    });
  });


  describe('inside a frame', () => {
    it('offers no code, no right and no way to another page, and disconnects in the protected window', async () => {
      const confirm = vi.fn(() => Promise.resolve());
      TestBed.configureTestingModule({ providers: [{ provide: KC_FRAME_OUTSIDE, useValue: { ownAddress: 'http://localhost:5100', confirm } }] });
      await create(list());
      fixture.componentRef.setInput('windowAt', 'home');
      await settle(fixture);
      http.match(() => true).forEach((request) => request.flush(false));

      expect(byId('kc-app-link-create')).toBeNull();
      expect(host.querySelector('.own-page-command, .client-sign-in, a[href]')).toBeNull();
      host.querySelector<HTMLButtonElement>('.client-revoke')!.click();

      expect(confirm).toHaveBeenCalledWith({ at: 'home', kind: 'app-revoke', ref: ACTIVE.id });
      await settle(fixture);
      http.match(() => true).forEach((request) => request.flush(list()));
      await settle(fixture);
    });
  });

  describe('details only for replacing, inside a frame', () => {
    const LISTED = { ...ACTIVE, maskKinds: ['lastName', 'street'] };
    const open = async (client: object) => {
      const confirm = vi.fn(() => Promise.resolve());
      TestBed.configureTestingModule({ providers: [{ provide: KC_FRAME_OUTSIDE, useValue: { ownAddress: 'http://localhost:5100', confirm } }] });
      await create(list([client as never]));
      fixture.componentRef.setInput('windowAt', 'home');
      await settle(fixture);
      return confirm;
    };
    const state = () => textOf(host.querySelector<HTMLElement>('.client-masking-state')!);
    const change = () => host.querySelector<HTMLButtonElement>('.client-masking-change')!;

    it('tells that they are off and which they are, and after the window what the server says then', async () => {
      const confirm = await open(LISTED);
      expect(state()).toContain('off');
      expect(textOf(byId('kc-app-link-masks-hint-a1'))).toContain('Last name and Street and house number');
      expect(host.querySelector('.client-masking')).toBeNull();

      await click(change());

      expect(confirm).toHaveBeenCalledWith({ at: 'home', kind: 'app-mask', ref: 'on-a1' });
      http.expectOne(CLIENTS_URL).flush(list([{ ...LISTED, masks: true } as never]));
      await settle(fixture);
      expect(state()).toContain('on');
    });

    it('leads to the window that takes them back', async () => {
      const confirm = await open({ ...LISTED, masks: true });

      await click(change());

      expect(confirm).toHaveBeenCalledWith({ at: 'home', kind: 'app-mask', ref: 'off-a1' });
      http.match(CLIENTS_URL).forEach((request) => request.flush(list()));
    });

    it('offers added details on their own', async () => {
      const confirm = await open({ ...LISTED, masks: true, unconfirmedMaskKinds: ['street'] });
      expect(textOf(host.querySelector<HTMLElement>('.client-masking-new')!)).not.toContain('tick');

      await click(host.querySelector<HTMLButtonElement>('.client-masking-allow')!);

      expect(confirm).toHaveBeenCalledWith({ at: 'home', kind: 'app-mask', ref: 'on-a1' });
      http.match(CLIENTS_URL).forEach((request) => request.flush(list()));
    });
  });

  describe('unsaved input', () => {
    const unsaved = (): boolean => TestBed.inject(KcUnsavedInputService).hasUnsavedInput();
    const once = (): boolean => TestBed.inject(KcUnsavedInputService).hasOnceValue();

    it('reports the connection code until it is hidden', async () => {
      await create();
      expect(unsaved()).toBe(false);
      await createCode();
      expect(once()).toBe(true);

      await click(byId('kc-app-link-dismiss'));
      expect(unsaved()).toBe(false);
    });
  });

  it('reports a value shown once while the code is being created', async () => {
    await create();
    const once = (): boolean => TestBed.inject(KcUnsavedInputService).hasOnceValue();

    await click(byId('kc-app-link-create'));
    const post = http.expectOne(CODES_URL);
    expect(once()).toBe(true);

    post.flush(null, { status: 500, statusText: 'x' });
    await settle(fixture);
    http.expectOne(CLIENTS_URL).flush(list());
    await settle(fixture);
    expect(once()).toBe(false);
  });
});
