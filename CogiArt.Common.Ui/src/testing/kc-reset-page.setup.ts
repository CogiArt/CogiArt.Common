// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Set up for every spec file (angular.json, setupFiles): the specs run without isolation and share one page, so what a test remembers
 * in the browser (language, theme) or writes to the page is taken back after it, whichever spec wrote it.
 */
import { afterEach } from 'vitest';

afterEach(() => {
  globalThis.localStorage.clear();
  globalThis.sessionStorage.clear();
  document.documentElement.removeAttribute('lang');
  document.documentElement.removeAttribute('data-theme');
});
