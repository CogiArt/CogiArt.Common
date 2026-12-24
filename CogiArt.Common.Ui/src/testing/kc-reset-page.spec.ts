// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

describe('the reset of the page between tests', () => {
  const KEY = 'kc-reset-probe.language';

  it('is left something by one test', () => {
    globalThis.localStorage.setItem(KEY, 'de');
    document.documentElement.lang = 'de';
    document.documentElement.setAttribute('data-theme', 'dark');
  });

  it('finds nothing of it in the next one', () => {
    expect(globalThis.localStorage.getItem(KEY)).toBeNull();
    expect(document.documentElement.getAttribute('lang')).toBeNull();
    expect(document.documentElement.getAttribute('data-theme')).toBeNull();
  });
});
