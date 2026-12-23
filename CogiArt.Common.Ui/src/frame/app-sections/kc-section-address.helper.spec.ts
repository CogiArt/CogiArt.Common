// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { kcSectionId, kcSectionKeyOf, kcSectionPath } from './kc-section-address.helper';

describe('section addresses', () => {
  it('names a section by one id, used in the page and in its address', () => {
    expect(kcSectionId('write')).toBe('kc-section-write');
    expect(kcSectionPath('/settings', 'write')).toBe('/settings#kc-section-write');
    expect(kcSectionKeyOf('kc-section-write')).toBe('write');
    expect(kcSectionKeyOf('kc-section-all')).toBe('all');
  });

  it('leaves every other fragment to the app, so its old links keep working', () => {
    expect(kcSectionKeyOf(null)).toBeNull();
    expect(kcSectionKeyOf('speech')).toBeNull();
    expect(kcSectionKeyOf('kc-section-boss')).toBeNull();
  });
});
