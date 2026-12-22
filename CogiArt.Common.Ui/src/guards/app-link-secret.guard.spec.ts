// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { readFileSync } from 'fs';
import { dirname, join, relative, resolve } from 'path';
import { fileURLToPath } from 'url';
import { BUILD_OUTPUT_FOLDERS, collectFiles } from '../testing/source-files.testing';

const UI_ROOT = resolve(dirname(fileURLToPath(import.meta.url)), '..', '..');
const APP_LINK_ROOT = join(UI_ROOT, 'src', 'app-link');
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

function appLinkSources(): string[] {
  return collectFiles(
    APP_LINK_ROOT,
    (path) => SCANNED_EXTENSIONS.some((ext) => path.endsWith(ext)) && !EXEMPT_SUFFIXES.some((suffix) => path.endsWith(suffix)),
    BUILD_OUTPUT_FOLDERS,
  );
}

describe('app link secret', () => {
  it('scans the app-link entry', () => {
    expect(appLinkSources().length).toBeGreaterThan(0);
  });

  it('never stores or logs anything in the app-link entry, so a link code lives only in the card that shows it', () => {
    const offenders = appLinkSources().flatMap((path) => {
      const text = readFileSync(path, 'utf8');
      return FORBIDDEN.filter((pattern) => pattern.test(text)).map((pattern) => `${toPosix(relative(UI_ROOT, path))} ${pattern}`);
    });

    expect(offenders).toEqual([]);
  });
});
