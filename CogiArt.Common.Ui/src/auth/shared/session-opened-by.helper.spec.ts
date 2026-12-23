// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { SIGNED_OUT } from './auth-test-setup.testing';
import { isLinkedSession } from './session-opened-by.helper';

describe('isLinkedSession', () => {
  it('is true only for a session the source opened; no value counts as own password', () => {
    expect(isLinkedSession({ ...SIGNED_OUT, state: 'SignedIn', openedBy: 'source' })).toBe(true);
    expect(isLinkedSession({ ...SIGNED_OUT, state: 'SignedIn', openedBy: 'password' })).toBe(false);
    expect(isLinkedSession({ ...SIGNED_OUT, state: 'SignedIn' })).toBe(false);
    expect(isLinkedSession(null)).toBe(false);
  });
});
