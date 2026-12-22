// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { TestBed } from '@angular/core/testing';
import { KC_HANDOVER_ID } from './kc-hand-over-id.token';

const UUID = /^[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$/;

describe('KC_HANDOVER_ID', () => {
  afterEach(() => vi.unstubAllGlobals());

  it('makes a new lower-case UUID also without crypto.randomUUID', () => {
    const real = globalThis.crypto;
    vi.stubGlobal('crypto', { getRandomValues: real.getRandomValues.bind(real) });
    const newId = TestBed.inject(KC_HANDOVER_ID);

    const first = newId();

    expect(first).toMatch(UUID);
    expect(newId()).not.toBe(first);
  });
});
