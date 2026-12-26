// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { DOCUMENT } from '@angular/common';
import { TestBed } from '@angular/core/testing';
import { KcOwnProofWholePage } from '../auth/own-proof/kc-own-proof-whole-page.interface';
import { KC_OWN_PROOF_SMALL_WINDOW } from '../auth/own-proof/kc-own-proof-small-window.token';
import { KC_OWN_PROOF_WHOLE_PAGE } from '../auth/own-proof/kc-own-proof-whole-page.token';
import { provideKcConfirmWholePage } from './provide-kc-confirm-whole-page';

describe('provideKcConfirmWholePage', () => {
  let steps: string[];

  const open = (search: string, pathname = '/modal/confirm', opener: unknown = null): void => {
    const view: Record<string, unknown> = { opener, location: { search, pathname, assign: (path: string) => steps.push(path) }, close: () => steps.push('close') };
    view['top'] = view;
    TestBed.configureTestingModule({ providers: [provideKcConfirmWholePage('/login'), { provide: DOCUMENT, useValue: { defaultView: view, querySelectorAll: () => [] } }] });
  };
  const at = (search: string, pathname?: string): KcOwnProofWholePage => {
    open(search, pathname);
    return TestBed.inject(KC_OWN_PROOF_WHOLE_PAGE)!;
  };

  beforeEach(() => (steps = []));

  it('leads to the same confirmation without the marks of the window', () => {
    expect(at('?id=request-1&ref=draft-1&window=1').address()).toBe('/modal/confirm?ref=draft-1&whole=1');
  });

  it.each(['', '?ref=a&ref=b', '?ref=..%2Fx', '?ref=https://elsewhere.example', '?page=/settings'])('leads nowhere from the address %s', (search) => {
    expect(at(search).address()).toBeNull();
  });

  it('leads nowhere from another page', () => {
    expect(at('?ref=draft-1', '/settings').address()).toBeNull();
  });

  it.each([
    ['?ref=draft-1', '/modal/confirm', null, true],
    ['?id=request-1&ref=draft-1&window=1', '/modal/confirm', null, true],
    ['?ref=draft-1&whole=1', '/modal/confirm', null, false],
    ['?whole=1', '/settings', {}, true],
    ['', '/settings', null, false],
  ])('knows for %s at %s with the opener %o whether the window is a small one: %s', (search, pathname, opener, small) => {
    open(search, pathname, opener);

    expect(TestBed.inject(KC_OWN_PROOF_SMALL_WINDOW)).toBe(small);
  });

  it('closes the window in a browser and tells the client in its window', () => {
    at('?ref=draft-1').leave();
    TestBed.resetTestingModule();
    at('?id=request-1&ref=draft-1&window=1').leave();

    expect(steps).toEqual(['close', '/__shell/confirm-end?id=request-1&status=cancelled']);
  });
});
