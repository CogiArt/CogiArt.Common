// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpHeaders, provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { NgbModal, NgbModalRef } from '@ng-bootstrap/ng-bootstrap';
import type { Mock } from 'vitest';
import { KC_BACKGROUND_REQUEST, RECOVERY_RESTRICTED, RECOVERY_RESTRICTED_HEADER } from '../../core';
import { settle, textOf, typeInto } from '../../testing/dom.testing';
import { kcTestConfig } from '../../testing/kc-test-config.testing';
import { kcTestTranslation, useEnglish } from '../../testing/kc-translation.testing';
import { DevicesSettings } from '../shared/devices-settings.interface';
import { PairedDevice } from '../shared/paired-device.interface';
import { KcDeviceCardComponent } from './kc-device-card.component';
import { KcUnsavedInputService } from '../../core';

const SETTINGS_URL = '/api/devices/settings';
const DEVICES_URL = '/api/devices';
const CODE_URL = '/api/devices/pairing-code';
const ID = '6f1c2b8e-1d2a-4c55-9a7e-0b1f2e3d4c5a';
const SETTINGS: DevicesSettings = {
  serverOrigin: 'https://app.example.org',
  linkScheme: 'kc-demo',
  scopes: ['fetch', 'read'],
  defaultScope: 'fetch',
  pairingCodeLifetimeMinutes: 10,
  maxActiveDevices: 10,
  idleExpiryDays: 90,
};
const ACTIVE: PairedDevice = {
  id: ID,
  name: 'DESKTOP-42',
  label: 'Office laptop',
  os: 'win',
  arch: 'x86-64',
  scope: 'fetch',
  displaySuffix: 'wxyz',
  state: 'Active',
  createdUtc: '2026-12-01T10:00:00Z',
  lastUsedUtc: '2026-12-02T10:00:00Z',
  revokedUtc: null,
  lastSeenIp: '198.51.100.4',
  origin: 'chrome-extension://abc',
};
const REVOKED: PairedDevice = { ...ACTIVE, id: 'other', label: null, name: 'Old phone', state: 'Revoked', lastUsedUtc: null, origin: null };

describe('KcDeviceCardComponent', () => {
  let fixture: ComponentFixture<KcDeviceCardComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let notifier: { error: Mock<(textKey: string) => void>; success: Mock<(textKey: string) => void> };

  const create = async (devices: readonly PairedDevice[] = [ACTIVE, REVOKED], settings: DevicesSettings = SETTINGS): Promise<void> => {
    notifier = { error: vi.fn<(textKey: string) => void>(), success: vi.fn<(textKey: string) => void>() };
    TestBed.configureTestingModule({
      imports: [KcDeviceCardComponent],
      providers: [provideHttpClient(), provideHttpClientTesting(), kcTestConfig({ notifier }), kcTestTranslation()],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(KcDeviceCardComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
    http.expectOne(SETTINGS_URL).flush(settings);
    http.expectOne(DEVICES_URL).flush(devices);
    await settle(fixture);
  };

  const field = <T extends HTMLElement>(id: string): T => host.querySelector(`#${id}`) as T;
  const rows = (): HTMLElement[] => Array.from(host.querySelectorAll<HTMLElement>('.device-row'));
  const click = async (element: HTMLElement): Promise<void> => {
    element.click();
    await settle(fixture);
  };
  const mockModal = (result: Promise<unknown>) =>
    vi
      .spyOn(TestBed.inject(NgbModal), 'open')
      .mockReturnValue({ componentInstance: { configure: vi.fn() }, result, dismiss: vi.fn() } as unknown as NgbModalRef);

  afterEach(() => {
    vi.useRealTimers();
    http.verify();
    TestBed.resetTestingModule();
  });

  it('shows the app texts, the limits and every device with what lets the owner spot a stranger', async () => {
    await create();

    expect(textOf(host)).toContain('A paired TestClient reads your data');
    expect(textOf(field('kc-devices-limits'))).toContain('10');
    const first = textOf(rows()[0]);
    expect(first).toContain('Office laptop');
    expect(first).toContain('DESKTOP-42');
    expect(first).toContain('win · x86-64');
    expect(first).toContain('198.51.100.4');
    expect(first).toContain('chrome-extension://abc');
    expect(textOf(rows()[1])).toContain('never used');
    expect(rows()[1].querySelector('.device-revoke')).toBeNull();
  });

  it('revokes after the question and reloads the list', async () => {
    await create();
    mockModal(Promise.resolve(true));

    await click(rows()[0].querySelector('.device-revoke') as HTMLElement);
    await settle(fixture);
    http.expectOne((request) => request.method === 'DELETE' && request.url === `${DEVICES_URL}/${ID}`).flush(null);
    http.expectOne(DEVICES_URL).flush([REVOKED]);
    await settle(fixture);

    expect(notifier.success).toHaveBeenCalledWith('devices.revoked');
    expect(rows().length).toBe(1);
  });

  it('moves the focus to the card heading once a revoke is confirmed, never onto a destructive button', async () => {
    await create();
    mockModal(Promise.resolve(true));
    const revoke = rows()[0].querySelector('.device-revoke') as HTMLElement;

    revoke.focus();
    await click(revoke);
    expect(document.activeElement).toBe(field('kc-devices-title'));
    http.expectOne((request) => request.method === 'DELETE').flush(null);
    http.expectOne(DEVICES_URL).flush([REVOKED]);
    await settle(fixture);

    expect(document.activeElement).toBe(field('kc-devices-title'));
  });

  it('keeps the focus on the card heading after the real question has closed and restored its own focus', async () => {
    await create();
    document.body.appendChild(host);
    const revoke = rows()[0].querySelector('.device-revoke') as HTMLElement;

    revoke.focus();
    await click(revoke);
    (document.querySelector('kc-confirm-dialog .btn-danger') as HTMLButtonElement).click();
    await settle(fixture);
    http.expectOne((request) => request.method === 'DELETE').flush(null);
    http.expectOne(DEVICES_URL).flush([REVOKED]);
    await new Promise((resolve) => setTimeout(resolve, 100));
    await settle(fixture);

    expect(document.querySelector('kc-confirm-dialog')).toBeNull();
    expect(document.activeElement).toBe(field('kc-devices-title'));
  });

  it('renames inline with Enter', async () => {
    await create();

    await click(rows()[0].querySelector('.device-rename') as HTMLElement);
    const input = rows()[0].querySelector('.rename-input') as HTMLInputElement;
    typeInto(input, 'Desk');
    input.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter' }));
    await settle(fixture);
    const put = http.expectOne((request) => request.method === 'PUT' && request.url === `${DEVICES_URL}/${ID}`);
    expect(put.request.body).toEqual({ label: 'Desk' });
    put.flush(null);
    http.expectOne(DEVICES_URL).flush([{ ...ACTIVE, label: 'Desk' }]);
    await settle(fixture);

    expect(textOf(rows()[0])).toContain('Desk');
    expect(rows()[0].querySelector('.rename-input')).toBeNull();
  });

  it('shows the restriction text when a recovery session tries to revoke', async () => {
    await create();
    mockModal(Promise.resolve(true));

    await click(rows()[0].querySelector('.device-revoke') as HTMLElement);
    await settle(fixture);
    http
      .expectOne((request) => request.method === 'DELETE')
      .flush(null, { status: 403, statusText: 'Forbidden', headers: new HttpHeaders({ [RECOVERY_RESTRICTED_HEADER]: RECOVERY_RESTRICTED }) });
    await settle(fixture);

    expect(textOf(field('kc-devices-error'))).not.toBe('');
    expect(notifier.success).not.toHaveBeenCalled();
  });

  describe('pairing panel', () => {
    const showCode = async (): Promise<void> => {
      await click(field('kc-devices-connect'));
      typeInto(field<HTMLInputElement>('kc-pairing-label'), 'Office');
      await settle(fixture);
      await click(field('kc-pairing-show-code'));
    };

    it('asks for a code with label and scope and shows it large with a countdown and the client link', async () => {
      await create();
      vi.useFakeTimers({ toFake: ['setInterval', 'clearInterval'] });
      await showCode();
      const post = http.expectOne((request) => request.method === 'POST' && request.url === CODE_URL);
      expect(post.request.body).toEqual({ label: 'Office', scope: 'fetch' });
      post.flush({ code: 'ABCD-EFGH', expiresUtc: new Date(Date.now() + 600_000).toISOString(), link: 'kc-demo://pair?server=x&code=ABCD-EFGH' });
      await settle(fixture);

      expect(textOf(field('kc-pairing-code'))).toBe('ABCD-EFGH');
      expect(textOf(field('kc-pairing-countdown'))).toMatch(/\d+:\d{2}/);
      expect(field('kc-pairing-open')).not.toBeNull();
    });

    it('does not offer a link that does not use the app scheme', async () => {
      await create();
      vi.useFakeTimers({ toFake: ['setInterval', 'clearInterval'] });
      await showCode();
      http.expectOne(CODE_URL).flush({ code: 'ABCD-EFGH', expiresUtc: new Date(Date.now() + 600_000).toISOString(), link: 'https://evil.example' });
      await settle(fixture);

      expect(field('kc-pairing-open')).toBeNull();
    });

    it('closes with the new device once the code is paired', async () => {
      await create();
      vi.useFakeTimers({ toFake: ['setInterval', 'clearInterval'] });
      await showCode();
      http.expectOne(CODE_URL).flush({ code: 'ABCD-EFGH', expiresUtc: new Date(Date.now() + 600_000).toISOString(), link: null });
      await settle(fixture);

      vi.advanceTimersByTime(2000);
      const poll = http.expectOne((request) => request.method === 'GET' && request.url === CODE_URL);
      expect(poll.request.context.get(KC_BACKGROUND_REQUEST)).toBe(true);
      poll.flush({ state: 'Paired', expiresUtc: null, deviceId: ID });
      await settle(fixture);
      http.expectOne(DEVICES_URL).flush([ACTIVE]);
      await settle(fixture);

      expect(field('kc-pairing')).toBeNull();
      expect(notifier.success).toHaveBeenCalledWith('devices.paired-done');
    });

    it('keeps polling while a right try is being written and closes once it is paired', async () => {
      await create();
      vi.useFakeTimers({ toFake: ['setInterval', 'clearInterval'] });
      await showCode();
      http.expectOne(CODE_URL).flush({ code: 'ABCD-EFGH', expiresUtc: new Date(Date.now() + 600_000).toISOString(), link: null });
      await settle(fixture);

      vi.advanceTimersByTime(2000);
      http.expectOne((request) => request.method === 'GET' && request.url === CODE_URL).flush({ state: 'Reserved', expiresUtc: null, deviceId: null });
      await settle(fixture);
      expect(field('kc-pairing-ended')).toBeNull();

      vi.advanceTimersByTime(2000);
      const poll = http.expectOne((request) => request.method === 'GET' && request.url === CODE_URL);
      expect(poll.request.context.get(KC_BACKGROUND_REQUEST)).toBe(true);
      poll.flush({ state: 'Paired', expiresUtc: null, deviceId: ID });
      await settle(fixture);
      http.expectOne(DEVICES_URL).flush([ACTIVE]);
      await settle(fixture);

      expect(field('kc-pairing')).toBeNull();
      expect(notifier.success).toHaveBeenCalledWith('devices.paired-done');
    });

    it('says why a burnt code ended and offers a new one', async () => {
      await create();
      vi.useFakeTimers({ toFake: ['setInterval', 'clearInterval'] });
      await showCode();
      http.expectOne(CODE_URL).flush({ code: 'ABCD-EFGH', expiresUtc: new Date(Date.now() + 600_000).toISOString(), link: null });
      await settle(fixture);

      vi.advanceTimersByTime(2000);
      http.expectOne((request) => request.method === 'GET' && request.url === CODE_URL).flush({ state: 'Burnt', expiresUtc: null, deviceId: null });
      await settle(fixture);

      expect(textOf(field('kc-pairing-ended'))).toContain('too often');
      await click(field('kc-pairing-new-code'));
      expect(field('kc-pairing-show-code')).not.toBeNull();
    });

    it('cancels a waiting code when closed', async () => {
      await create();
      vi.useFakeTimers({ toFake: ['setInterval', 'clearInterval'] });
      await showCode();
      http.expectOne(CODE_URL).flush({ code: 'ABCD-EFGH', expiresUtc: new Date(Date.now() + 600_000).toISOString(), link: null });
      await settle(fixture);

      await click(field('kc-pairing-close'));
      http.expectOne((request) => request.method === 'DELETE' && request.url === CODE_URL).flush(null);
      await settle(fixture);

      expect(field('kc-pairing')).toBeNull();
      expect(field('kc-devices-connect')).not.toBeNull();
    });

    it('cancels a waiting code when the page is left, quietly', async () => {
      await create();
      vi.useFakeTimers({ toFake: ['setInterval', 'clearInterval'] });
      await showCode();
      http.expectOne(CODE_URL).flush({ code: 'ABCD-EFGH', expiresUtc: new Date(Date.now() + 600_000).toISOString(), link: null });
      await settle(fixture);

      fixture.destroy();
      http
        .expectOne((request) => request.method === 'DELETE' && request.url === CODE_URL)
        .flush(null, { status: 500, statusText: 'Server Error' });

      expect(notifier.error).not.toHaveBeenCalled();
      vi.advanceTimersByTime(4000);
      http.expectNone(CODE_URL);
    });

    it('leaves nothing to cancel when the page is left without a waiting code', async () => {
      await create();
      await click(field('kc-devices-connect'));

      fixture.destroy();

      http.expectNone((request) => request.method === 'DELETE');
    });


    it('says that a proof is needed, not that there are too many devices', async () => {
      await create();
      await showCode();
      http.expectOne(CODE_URL).flush({ title: 'authenticatorRequired' }, { status: 409, statusText: 'Conflict', headers: { 'X-Kc-Fresh-Sign-In': 'proof' } });
      await settle(fixture);

      expect(textOf(field('kc-pairing-error'))).toContain('Not confirmed');
    });
    it('shows the refusal of a full device list', async () => {
      await create();
      await showCode();
      http.expectOne(CODE_URL).flush({ title: 'TooManyDevices' }, { status: 409, statusText: 'Conflict' });
      await settle(fixture);

      expect(textOf(field('kc-pairing-error'))).toContain('maximum number of active devices');
    });
  });

  describe('focus of an opened part', () => {
    it('returns to the rename button of the device when renaming ends', async () => {
      await create();
      const rename = (): HTMLElement => rows()[0].querySelector('.device-rename') as HTMLElement;

      await click(rename());
      (rows()[0].querySelector('.rename-input') as HTMLInputElement).dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape' }));
      await settle(fixture);

      expect(document.activeElement).toBe(rename());
    });
  });


  describe('unsaved input', () => {
    const unsaved = (): boolean => TestBed.inject(KcUnsavedInputService).hasUnsavedInput();
    const once = (): boolean => TestBed.inject(KcUnsavedInputService).hasOnceValue();

    it('reports a changed name in the rename field, not an untouched one', async () => {
      await create();
      await click(rows()[0].querySelector('.device-rename') as HTMLElement);
      expect(unsaved()).toBe(false);

      typeInto(rows()[0].querySelector('.rename-input') as HTMLInputElement, 'Another name');
      expect(unsaved()).toBe(true);
    });

    it('reports the typed name of a new device, then the pairing code until the panel is closed', async () => {
      await create();
      await click(field('kc-devices-connect'));
      expect(unsaved()).toBe(false);
      typeInto(field<HTMLInputElement>('kc-pairing-label'), 'Laptop');
      expect(unsaved()).toBe(true);
      expect(once()).toBe(false);

      await click(field('kc-pairing-show-code'));
      http.expectOne({ method: 'POST', url: CODE_URL }).flush({ code: 'ABCD-EFGH', expiresUtc: '2999-01-01T00:00:00Z', link: null });
      await settle(fixture);
      expect(once()).toBe(true);

      await click(field('kc-pairing-close'));
      http.expectOne({ method: 'DELETE', url: CODE_URL }).flush(null);
      expect(unsaved()).toBe(false);
    });
  });

  describe('focus and unsaved state of the pairing panel', () => {
    const once = (): boolean => TestBed.inject(KcUnsavedInputService).hasOnceValue();
    const focused = (): Element | null => document.activeElement;
    const CREATED = { code: 'ABCD-EFGH', expiresUtc: '2099-01-01T00:00:00Z', link: null };
    const openPairing = async (): Promise<void> => {
      await create();
      await click(field('kc-devices-connect'));
    };
    const showCode = async (): Promise<void> => {
      await click(field('kc-pairing-show-code'));
      http.expectOne(CODE_URL).flush(CREATED);
      await settle(fixture);
    };
    const close = async (): Promise<void> => {
      await click(field('kc-pairing-close'));
      http.match((request) => request.url.startsWith(CODE_URL)).forEach((entry) => entry.flush(null));
      await settle(fixture);
    };

    afterEach(() => host.remove());

    it('shows the step when a code needs a proof and asks for it once more after that', async () => {
      await openPairing();
      await click(field('kc-pairing-show-code'));
      http.expectOne(CODE_URL).flush(null, { status: 403, statusText: 'no', headers: { 'X-Kc-Fresh-Sign-In': 'required' } });
      await settle(fixture);
      http.expectOne('/api/session/second-factor').flush({ totpEnabled: false });
      await settle(fixture);
      typeInto(field<HTMLInputElement>('kc-step-up-password'), 'secret');
      await click(field('kc-step-up-submit'));
      http.expectOne('/api/session/step-up').flush(null);
      await settle(fixture);

      http.expectOne(CODE_URL).flush(CREATED);
      await settle(fixture);
      expect(field('kc-step-up')).toBeNull();
      expect(field('kc-pairing-copy')).not.toBeNull();
      await close();
    });

    it('reports a value shown once while the code is being created, also without a name', async () => {
      await openPairing();

      await click(field('kc-pairing-show-code'));

      expect(once()).toBe(true);
      http.expectOne(CODE_URL).flush(CREATED);
      await settle(fixture);
      await close();
    });

    it('goes to the name field on open, the copy button for the code and back to the connect button', async () => {
      await create();
      document.body.appendChild(host);

      await click(field('kc-devices-connect'));
      expect(focused()).toBe(field('kc-pairing-label'));

      await showCode();
      expect(focused()).toBe(field('kc-pairing-copy'));

      await close();
      expect(focused()).toBe(field('kc-devices-connect'));
    });

    it('goes to the connect button after pairing', async () => {
      await openPairing();
      document.body.appendChild(host);

      (fixture.componentInstance as unknown as { onPaired: () => void }).onPaired();
      await settle(fixture);
      http.expectOne(DEVICES_URL).flush([ACTIVE]);
      await settle(fixture);

      expect(focused()).toBe(field('kc-devices-connect'));
    });

    it('goes to the label field when a rename starts', async () => {
      await create();
      document.body.appendChild(host);

      await click(rows()[0].querySelector('.device-rename') as HTMLElement);

      expect(focused()).toBe(host.querySelector('.rename-input'));
    });
  });
});
