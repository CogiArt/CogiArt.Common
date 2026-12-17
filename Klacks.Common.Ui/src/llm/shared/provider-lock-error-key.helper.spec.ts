// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { PROVIDER_SETTINGS_LOCKED_KEY, providerLockErrorKey } from './provider-lock-error-key.helper';

describe('providerLockErrorKey', () => {
  it('names the lock text for the 403 of the lock (the problem title the API sends)', () => {
    expect(providerLockErrorKey(403, { type: 'x', title: 'providerSettingsLocked', status: 403 })).toBe(PROVIDER_SETTINGS_LOCKED_KEY);
    expect(PROVIDER_SETTINGS_LOCKED_KEY).toBe('ai-settings.provider.locked');
  });

  it.each([
    [403, { title: 'Forbidden' }],
    [403, null],
    [403, 'providerSettingsLocked'],
    [400, { title: 'providerSettingsLocked' }],
    [409, { title: 'providerSettingsLocked' }],
  ])('gives null for status %s and body %j, so the caller keeps its own text', (status, body) => {
    expect(providerLockErrorKey(status, body)).toBeNull();
  });
});
