// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpTestingController } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { KC_FRAME_OUTSIDE } from '../../frame/outside/kc-frame-outside.token';
import { settle, textOf, typeInto } from '../../testing/dom.testing';
import { configureAuthTest } from '../shared/auth-test-setup.testing';
import { KcPasskeyBrowser } from './kc-passkey-browser.service';
import { KcPasskeyCardComponent } from './kc-passkey-card.component';
import { assertionJson, attestationJson, fromBase64Url, toBase64Url } from './kc-passkey-codec.helper';

const URL = '/api/session/passkeys';
const KEY = { id: 'k1', name: 'Laptop', createdUtc: '2026-12-26T09:00:00Z', lastUsedUtc: null };

describe('KcPasskeyCardComponent', () => {
  let fixture: ComponentFixture<KcPasskeyCardComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;

  const create = async (): Promise<void> => {
    const context = configureAuthTest(KcPasskeyCardComponent, [{ provide: KcPasskeyBrowser, useValue: { available: true, create: () => Promise.resolve({ id: 'new' }) } }]);
    http = context.http;
    fixture = TestBed.createComponent(KcPasskeyCardComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
  };
  const list = async (items: unknown[], address = location.origin, maxPasskeys = 5): Promise<void> => {
    http.expectOne(URL).flush({ address, maxPasskeys, items });
    await settle(fixture);
  };

  afterEach(() => {
    http.verify();
    TestBed.resetTestingModule();
  });

  it('shows nothing where the house has no passkeys', async () => {
    await create();
    http.expectOne(URL).flush(null, { status: 404, statusText: 'no' });
    await settle(fixture);

    expect(host.querySelector('section')).toBeNull();
  });

  it('inside the frame shows nothing and calls no passkey route', async () => {
    const context = configureAuthTest(KcPasskeyCardComponent, [{ provide: KC_FRAME_OUTSIDE, useValue: {} }]);
    http = context.http;
    fixture = TestBed.createComponent(KcPasskeyCardComponent);
    await settle(fixture);

    expect((fixture.nativeElement as HTMLElement).querySelector('section')).toBeNull();
  });

  it('lists the passkeys with the way back in and adds one under its name', async () => {
    await create();
    await list([KEY]);
    expect(textOf(host)).toContain('Laptop');
    expect(host.querySelector('#kc-passkey-recovery')).not.toBeNull();

    typeInto(host.querySelector('#kc-passkey-name') as HTMLInputElement, ' Telefon ');
    await settle(fixture);
    (host.querySelector('#kc-passkey-add') as HTMLButtonElement).click();
    await settle(fixture);
    http.expectOne(`${URL}/options`).flush({ challengeId: 'c', options: {}, expiresUtc: 'x' });
    await settle(fixture);
    const register = http.expectOne(URL);
    expect(register.request.body).toEqual({ challengeId: 'c', name: 'Telefon', credential: { id: 'new' } });
    register.flush(null, { status: 201, statusText: 'ok' });
    await settle(fixture);
    await list([KEY]);
  });

  it('removes a passkey', async () => {
    await create();
    await list([KEY]);

    (host.querySelector('.remove') as HTMLButtonElement).click();
    await settle(fixture);
    const removal = http.expectOne(`${URL}/k1`);
    expect(removal.request.method).toBe('DELETE');
    removal.flush(null);
    await settle(fixture);
    await list([]);
    expect(host.querySelector('#kc-passkey-none')).not.toBeNull();
  });

  it('names the other address instead of offering to add', async () => {
    await create();
    await list([], 'https://haus.example');

    expect(textOf(host.querySelector('#kc-passkey-address') as HTMLElement)).toContain('haus.example');
    expect(host.querySelector('#kc-passkey-add')).toBeNull();
  });

  it('adds no more than the limit', async () => {
    await create();
    await list([KEY], location.origin, 1);

    expect(host.querySelector('#kc-passkey-full')).not.toBeNull();
  });

  it('sends no results of browser extensions', () => {
    const bytes = new Uint8Array([1]).buffer;
    const response = { authenticatorData: bytes, clientDataJSON: bytes, signature: bytes, userHandle: null, attestationObject: bytes };
    const credential = {
      id: 'AQ', rawId: bytes, type: 'public-key', response, getClientExtensionResults: () => ({ credProps: { rk: true } }),
    } as unknown as PublicKeyCredential;

    expect(assertionJson(credential)['clientExtensionResults']).toEqual({});
    expect(attestationJson(credential)['clientExtensionResults']).toEqual({});
  });

  it('reads and writes base64url without padding', () => {
    expect(toBase64Url(fromBase64Url('-_8'))).toBe('-_8');
  });
});
