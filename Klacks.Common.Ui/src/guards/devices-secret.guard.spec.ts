// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { readFileSync } from 'fs';
import { dirname, join, relative, resolve } from 'path';
import { fileURLToPath } from 'url';
import { BUILD_OUTPUT_FOLDERS, collectFiles } from '../testing/source-files.testing';

const UI_ROOT = resolve(dirname(fileURLToPath(import.meta.url)), '..', '..');
const DEVICES_ROOT = join(UI_ROOT, 'src', 'devices');
const SCANNED_EXTENSIONS: readonly string[] = ['.ts', '.html'];
const EXEMPT_SUFFIXES: readonly string[] = ['.spec.ts', '.testing.ts'];
const FORBIDDEN: readonly RegExp[] = [
  /\blocalStorage\b/,
  /\bsessionStorage\b/,
  /\bindexedDB\b/,
  /\bdocument\.cookie\b/,
  /\bconsole\./,
  /\bPreferenceStorage\w*/,
  /\bRouter\b/,
  /\bhistory\.(push|replace)State\b/,
];
const toPosix = (value: string): string => value.split('\\').join('/');

function devicesSources(): string[] {
  return collectFiles(
    DEVICES_ROOT,
    (path) => SCANNED_EXTENSIONS.some((ext) => path.endsWith(ext)) && !EXEMPT_SUFFIXES.some((suffix) => path.endsWith(suffix)),
    BUILD_OUTPUT_FOLDERS,
  );
}

describe('devices pairing code', () => {
  it('scans the devices entry', () => {
    expect(devicesSources().length).toBeGreaterThan(0);
  });

  it('never stores, logs or routes anything in the devices entry, so a code lives only in the pairing panel', () => {
    const offenders = devicesSources().flatMap((path) => {
      const text = readFileSync(path, 'utf8');
      return FORBIDDEN.filter((pattern) => pattern.test(text)).map((pattern) => `${toPosix(relative(UI_ROOT, path))} ${pattern}`);
    });

    expect(offenders).toEqual([]);
  });
});
