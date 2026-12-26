// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { DOCUMENT } from '@angular/common';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { NgbActiveModal } from '@ng-bootstrap/ng-bootstrap';
import { KcOwnProofDialogComponent } from '../auth/own-proof/kc-own-proof-dialog.component';
import { configureAuthTest } from '../auth/shared/auth-test-setup.testing';
import { settle, textOf } from '../testing/dom.testing';
import { provideKcConfirmWholePage } from './provide-kc-confirm-whole-page';

const ORIGIN = 'https://app.example';

describe('The confirmation window of the client on the way to the whole page', () => {
  let fixture: ComponentFixture<KcOwnProofDialogComponent>;
  let steps: string[];

  beforeEach(async () => {
    steps = [];
    const location = { origin: ORIGIN, pathname: '/modal/confirm', search: '?id=request-1&ref=draft-1&window=1', assign: (path: string) => steps.push(path) };
    const view: Window = new Proxy(window, {
      get: (target, property) => {
        if (property === 'location') return location;
        if (property === 'top') return view;
        if (property === 'opener') return null;
        if (property === 'open') return (address: string, name: string, features: string) => (steps.push(`open ${address} ${name} ${features}`), null);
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
    configureAuthTest(KcOwnProofDialogComponent, [
      { provide: DOCUMENT, useValue: fakeDocument },
      { provide: NgbActiveModal, useValue: { close: () => steps.push('close'), dismiss: () => steps.push('dismiss') } },
      provideKcConfirmWholePage('/login'),
    ]);
    fixture = TestBed.createComponent(KcOwnProofDialogComponent);
    fixture.componentInstance.configure({ mode: 'whole-page', action: null, errorKey: null });
    await settle(fixture);
  });

  it('opens the page in the browser, which gives no window back, says nothing about it and tells the client that the window ends', async () => {
    const host = fixture.nativeElement as HTMLElement;
    const alert = (): string => textOf(host.querySelector('[role="alert"]'));
    const before = alert();

    host.querySelector<HTMLButtonElement>('#kc-own-proof-open-whole-page')!.click();
    await settle(fixture);

    expect(steps).toEqual([
      `open ${ORIGIN}/modal/confirm?ref=draft-1&whole=1 _blank noopener`,
      'dismiss',
      '/__shell/confirm-end?id=request-1&status=cancelled',
    ]);
    expect(alert()).toBe(before);
  });
});
