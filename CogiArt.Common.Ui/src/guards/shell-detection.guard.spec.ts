// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Guard: the client shell is detected only through the global marker, never through a query parameter, and the marker name is spelled
 * only in core/shell/kc-shell.constants.ts (and specs); no app-specific alias of the marker exists in library or demo sources.
 */
import { readFileSync } from 'fs';
import { dirname, join, relative, resolve } from 'path';
import { fileURLToPath } from 'url';
import { BUILD_OUTPUT_FOLDERS, DEMO_SOURCE_ROOT, collectFiles } from '../testing/source-files.testing';
import { KC_SHELL_MARKER } from '../core/shell/kc-shell.constants';

const UI_ROOT = resolve(dirname(fileURLToPath(import.meta.url)), '..', '..');
const SOURCE_ROOTS: readonly string[] = [join(UI_ROOT, 'src'), resolve(UI_ROOT, DEMO_SOURCE_ROOT)];
const CONSTANTS_FILE = 'src/core/shell/kc-shell.constants.ts';
const EXEMPT_SUFFIXES: readonly string[] = ['.spec.ts', '.testing.ts'];
const QUERY_SHELL_PATTERNS: readonly RegExp[] = [/\bshell=/, /[?&]shell\b/, /\bget\(\s*['"]shell['"]\s*\)/];
const SEARCH_PARAMS = /searchParams|URLSearchParams|location\.search/;
const SHELL_WORD = /shell/i;
const ALIAS_PATTERN = /__[A-Z][A-Z0-9]*_SHELL__/g;
const toPosix = (value: string): string => value.split('\\').join('/');

const sources = (): { path: string; text: string }[] =>
  SOURCE_ROOTS.flatMap((root) =>
    collectFiles(root, (path) => path.endsWith('.ts') && !EXEMPT_SUFFIXES.some((suffix) => path.endsWith(suffix)), [
      ...BUILD_OUTPUT_FOLDERS,
      'guards',
      'testing',
    ]),
  ).map((path) => ({ path: toPosix(relative(UI_ROOT, path)), text: readFileSync(path, 'utf8') }));

describe('shell detection', () => {
  it('scans library and demo sources', () => {
    const paths = sources().map((source) => source.path);

    expect(paths).toContain(CONSTANTS_FILE);
    expect(paths.some((path) => path.startsWith('../demo/'))).toBe(true);
  });

  it('uses no query parameter to detect the shell', () => {
    const offenders = sources()
      .filter(
        ({ text }) =>
          QUERY_SHELL_PATTERNS.some((pattern) => pattern.test(text)) || (SEARCH_PARAMS.test(text) && SHELL_WORD.test(text)),
      )
      .map(({ path }) => path);

    expect(offenders).toEqual([]);
  });

  it('spells the marker name only in the constants file', () => {
    const offenders = sources()
      .filter(({ path, text }) => path !== CONSTANTS_FILE && text.includes(KC_SHELL_MARKER))
      .map(({ path }) => path);

    expect(offenders).toEqual([]);
  });

  it('knows no app-specific alias of the marker', () => {
    const offenders = sources()
      .filter(({ text }) => [...text.matchAll(ALIAS_PATTERN)].some((match) => match[0] !== KC_SHELL_MARKER))
      .map(({ path }) => path);

    expect(offenders).toEqual([]);
  });
});
