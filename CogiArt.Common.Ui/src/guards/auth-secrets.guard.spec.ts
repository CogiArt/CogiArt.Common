// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { readFileSync } from 'fs';
import { dirname, join, relative, resolve } from 'path';
import { fileURLToPath } from 'url';
import { BUILD_OUTPUT_FOLDERS, collectFiles } from '../testing/source-files.testing';

const UI_ROOT = resolve(dirname(fileURLToPath(import.meta.url)), '..', '..');
const AUTH_ROOT = join(UI_ROOT, 'src', 'auth');
const SCANNED_EXTENSIONS: readonly string[] = ['.ts', '.html'];
const EXEMPT_SUFFIXES: readonly string[] = ['.spec.ts', '.testing.ts'];
const FORBIDDEN: readonly RegExp[] = [
  /\blocalStorage\b/,
  /\bsessionStorage\b/,
  /\bindexedDB\b/,
  /\bdocument\.cookie\b/,
  /\bconsole\./,
  /\bPreferenceStorage\w*/,
];
const toPosix = (value: string): string => value.split('\\').join('/');

function authSources(): string[] {
  return collectFiles(
    AUTH_ROOT,
    (path) => SCANNED_EXTENSIONS.some((ext) => path.endsWith(ext)) && !EXEMPT_SUFFIXES.some((suffix) => path.endsWith(suffix)),
    BUILD_OUTPUT_FOLDERS,
  );
}

/**
 * The auth entry remembers one thing in the browser, through KcKeptSignOutService of the core entry: that the person signed out on a page. That
 * service takes no value, so no password, code or secret can be stored through it.
 */
describe('auth secrets', () => {
  it('scans the auth entry', () => {
    expect(authSources().length).toBeGreaterThan(0);
  });

  it('never stores or logs anything in the auth entry, so passwords, codes, secrets and recovery codes live only in the cards', () => {
    const offenders = authSources().flatMap((path) => {
      const text = readFileSync(path, 'utf8');
      return FORBIDDEN.filter((pattern) => pattern.test(text)).map((pattern) => `${toPosix(relative(UI_ROOT, path))} ${pattern}`);
    });

    expect(offenders).toEqual([]);
  });
});
