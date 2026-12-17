// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { missingAppKeys } from './missing-app-keys.helper';

describe('missingAppKeys', () => {
  it('lists the required app texts a language file lacks or leaves empty', () => {
    expect(missingAppKeys({})).toEqual(['profile.settings.language-hint']);
    expect(missingAppKeys({ 'profile.settings.language-hint': '  ' })).toEqual(['profile.settings.language-hint']);
  });

  it('lists nothing when the app brings every required text', () => {
    expect(missingAppKeys({ 'profile.settings.language-hint': 'A hint.' })).toEqual([]);
  });
});
