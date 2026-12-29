// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { DOCUMENT } from '@angular/common';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { NgbActiveModal } from '@ng-bootstrap/ng-bootstrap';
import { settle } from '../../testing/dom.testing';
import { KcOwnProofDialogComponent } from '../own-proof/kc-own-proof-dialog.component';
import { KcOwnProofQuestion } from '../own-proof/kc-own-proof-question.interface';
import { KC_OWN_PROOF_SMALL_WINDOW } from '../own-proof/kc-own-proof-small-window.token';
import { KC_OWN_PROOF_WHOLE_PAGE } from '../own-proof/kc-own-proof-whole-page.token';
import { configureAuthTest } from '../shared/auth-test-setup.testing';
import { KcPasskeyBrowser } from './kc-passkey-browser.service';

const PAGE = '/modal/confirm?ref=draft-1';
const FAILED = 'auth.proof.passkey-failed';

describe('KcOwnProofDialogComponent on the way to the whole page', () => {
  let fixture: ComponentFixture<KcOwnProofDialogComponent>;
  let host: HTMLElement;
  let steps: string[];
  let page: string | null;
  let smallWindow: boolean;
  let available: boolean;
  let known: boolean;

  const create = async (mode: KcOwnProofQuestion['mode'], errorKey: string | null = null, passkeysAt = location.origin): Promise<void> => {
    const view = new Proxy(window, {
      get: (target, property) => {
        if (property === 'open') return (...given: unknown[]) => void steps.push(`open ${given.join(' ')}`);
        const value = Reflect.get(target, property) as unknown;
        return typeof value === 'function' && !/^[A-Z]/.test(String(property)) ? value.bind(target) : value;
      },
    });
    const fakeDocument = new Proxy(document, {
      get: (target, property) => {
        if (property === 'defaultView') return view;
        const value = Reflect.get(target, property) as unknown;
        return typeof value === 'function' ? value.bind(target) : value;
      },
    });
    const context = configureAuthTest(KcOwnProofDialogComponent, [
      { provide: DOCUMENT, useValue: fakeDocument },
      { provide: NgbActiveModal, useValue: { close: (answer: unknown) => steps.push(`close ${String(answer)}`), dismiss: () => steps.push('dismiss') } },
      { provide: KC_OWN_PROOF_SMALL_WINDOW, useValue: smallWindow },
      { provide: KC_OWN_PROOF_WHOLE_PAGE, useValue: { address: () => page, leave: () => steps.push('leave') } },
      { provide: KcPasskeyBrowser, useValue: { available } },
    ]);
    fixture = TestBed.createComponent(KcOwnProofDialogComponent);
    host = fixture.nativeElement as HTMLElement;
    fixture.componentInstance.configure({ mode, action: null, errorKey });
    await settle(fixture);
    if (mode === 'passkey') {
      const list = context.http.expectOne('/api/session/passkeys');
      if (known) list.flush({ address: passkeysAt, maxPasskeys: 5, items: [] });
      else list.flush(null, { status: 503, statusText: 'no' });
      await settle(fixture);
    }
  };
  const button = (): HTMLButtonElement | null => host.querySelector('#kc-own-proof-open-whole-page');

  beforeEach(() => {
    steps = [];
    page = PAGE;
    smallWindow = true;
    available = true;
    known = true;
  });

  afterEach(() => TestBed.resetTestingModule());

  it('is not offered while the passkey can be used', async () => {
    await create('passkey');

    expect(button()).toBeNull();
  });

  it.each([
    ['another address', () => create('passkey', null, 'https://haus.example')],
    ['a browser without passkeys', () => ((available = false), create('passkey'))],
    ['a cancelled or refused passkey', () => create('passkey', FAILED)],
    ['a list that does not load', () => ((known = false), create('passkey'))],
    ['a change that takes no passkey', () => create('whole-page')],
  ])('is offered for %s, still without a field', async (_, show) => {
    await show();

    expect(button()).not.toBeNull();
    expect(host.querySelectorAll('input')).toHaveLength(0);
  });

  it('is not offered for a locked proof: the whole page is locked as well', async () => {
    await create('locked');

    expect(button()).toBeNull();
  });

  it('opens exactly this page at the own address without a tie to the window, and ends the window', async () => {
    await create('passkey', FAILED);

    button()!.click();

    expect(steps).toEqual([`open ${location.origin}${PAGE} _blank noopener`, 'dismiss', 'leave']);
  });

  it.each([null, 'https://elsewhere.example/', '//elsewhere.example/x', 'javascript:alert(1)'])('is not offered for the page %s', async (address) => {
    page = address;
    await create('passkey', FAILED);

    expect(button()).toBeNull();
  });

  it('is not offered on the whole page itself', async () => {
    smallWindow = false;
    await create('passkey', FAILED);

    expect(button()).toBeNull();
    expect(host.querySelector('#kc-own-proof-password-instead')).not.toBeNull();
  });
});
