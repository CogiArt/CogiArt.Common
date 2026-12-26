// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ComponentFixture, TestBed } from '@angular/core/testing';
import { NgbActiveModal } from '@ng-bootstrap/ng-bootstrap';
import { settle } from '../../testing/dom.testing';
import { KcOwnProofDialogComponent } from '../own-proof/kc-own-proof-dialog.component';
import { KC_OWN_PROOF_SMALL_WINDOW } from '../own-proof/kc-own-proof-small-window.token';
import { configureAuthTest } from '../shared/auth-test-setup.testing';
import { KcPasskeyBrowser } from './kc-passkey-browser.service';

describe('KcOwnProofDialogComponent with a passkey offered', () => {
  let fixture: ComponentFixture<KcOwnProofDialogComponent>;
  let host: HTMLElement;

  const create = async (smallWindow: boolean, address: string | null): Promise<void> => {
    const context = configureAuthTest(KcOwnProofDialogComponent, [
      { provide: NgbActiveModal, useValue: { close: vi.fn(), dismiss: vi.fn() } },
      { provide: KC_OWN_PROOF_SMALL_WINDOW, useValue: smallWindow },
      { provide: KcPasskeyBrowser, useValue: { available: true } },
    ]);
    fixture = TestBed.createComponent(KcOwnProofDialogComponent);
    host = fixture.nativeElement as HTMLElement;
    fixture.componentInstance.configure({ mode: 'passkey', action: null, errorKey: null });
    await settle(fixture);
    const list = context.http.expectOne('/api/session/passkeys');
    if (address === null) list.flush(null, { status: 503, statusText: 'no' });
    else list.flush({ address, maxPasskeys: 5, items: [] });
    await settle(fixture);
  };
  const confirm = (): HTMLButtonElement => host.querySelector('#kc-own-proof-passkey') as HTMLButtonElement;

  afterEach(() => TestBed.resetTestingModule());

  it('asks only to confirm or cancel in a small window, without any field', async () => {
    await create(true, location.origin);

    expect(host.querySelectorAll('input')).toHaveLength(0);
    expect(host.querySelector('#kc-own-proof-password-instead')).toBeNull();
    expect(host.querySelector('#kc-own-proof-cancel')).not.toBeNull();
    expect(confirm().disabled).toBe(false);
  });

  it('keeps a way to password and code on the whole page', async () => {
    await create(false, location.origin);

    expect(host.querySelector('#kc-own-proof-password-instead')).not.toBeNull();
  });

  it('names the address the passkeys belong to instead of offering one', async () => {
    await create(true, 'https://haus.example');

    expect(host.querySelector('#kc-own-proof-address')?.textContent).toContain('haus.example');
    expect(confirm().disabled).toBe(true);
  });

  it.each([null, ''])('offers no passkey while its address is not known (%s)', async (address) => {
    await create(false, address);

    expect(confirm().disabled).toBe(true);
    expect(host.querySelector('#kc-own-proof-error')).not.toBeNull();
    expect(host.querySelector('#kc-own-proof-password-instead')).not.toBeNull();
  });
});
