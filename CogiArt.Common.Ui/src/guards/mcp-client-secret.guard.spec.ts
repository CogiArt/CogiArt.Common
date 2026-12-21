// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Guard for the McpClient entry: the token of another app lives only in its password field until submit, then in one local variable
 * and the request body. The code calls it "token" or "secret", so the rules look for both words.
 */
import { readFileSync } from 'fs';
import { dirname, join, relative, resolve } from 'path';
import { fileURLToPath } from 'url';
import { BUILD_OUTPUT_FOLDERS, collectFiles } from '../testing/source-files.testing';

const UI_ROOT = resolve(dirname(fileURLToPath(import.meta.url)), '..', '..');
const ENTRY_ROOT = join(UI_ROOT, 'src', 'mcp-client');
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
const SIGNAL_CALL = /\b(?:signal|computed|linkedSignal|model)\s*[<(]/;
const TOKEN_WORD = /token|secret/i;
const signalWithToken = (line: string): boolean => SIGNAL_CALL.test(line) && TOKEN_WORD.test(line);
const TOKEN_INTERPOLATION = /\$\{[^}]*\b(?:token|secret)\b[^}]*\}/;
const PASSWORD_INPUT = /<input\b[^>]*type="password"[^>]*>/g;
const BOUND_VALUE = /\[value\]|\(input\)|ngModel|formControl/;
const toPosix = (value: string): string => value.split('\\').join('/');

function entrySources(): string[] {
  return collectFiles(
    ENTRY_ROOT,
    (path) => SCANNED_EXTENSIONS.some((ext) => path.endsWith(ext)) && !EXEMPT_SUFFIXES.some((suffix) => path.endsWith(suffix)),
    BUILD_OUTPUT_FOLDERS,
  );
}

function offendingLines(offends: (line: string) => boolean): string[] {
  return entrySources().flatMap((path) =>
    readFileSync(path, 'utf8')
      .split('\n')
      .filter((line) => offends(line))
      .map((line) => `${toPosix(relative(UI_ROOT, path))}: ${line.trim()}`),
  );
}

const RULE =
  'mcp-client token: the entry never stores, logs or routes anything; no line that creates a signal, computed, linkedSignal or model ' +
  'names a token or secret (it would outlive the submit); no template placeholder puts a token or secret variable into a built string such as a URL ' +
  '(SECRET_SEGMENT, a route constant, stays legal); no password field binds its value ([value], (input), ngModel, formControl)';

describe(RULE, () => {
  it('scans the mcp-client entry and finds its password fields', () => {
    expect(entrySources().length).toBeGreaterThan(0);
    const passwordFields = entrySources().flatMap((path) => [...readFileSync(path, 'utf8').matchAll(PASSWORD_INPUT)]);
    expect(passwordFields.length).toBeGreaterThanOrEqual(2);
  });

  it('never stores, logs or routes anything in the mcp-client entry', () => {
    const offenders = entrySources().flatMap((path) => {
      const text = readFileSync(path, 'utf8');
      return FORBIDDEN.filter((pattern) => pattern.test(text)).map((pattern) => `${toPosix(relative(UI_ROOT, path))} ${pattern}`);
    });

    expect(offenders).toEqual([]);
  });

  it('keeps a token out of every signal, so it does not outlive the submit', () => {
    expect(signalWithToken("readonly tokenDraft = signal('');")).toBe(true);
    expect(signalWithToken('readonly draft = signal<string>(this.token);')).toBe(true);
    expect(signalWithToken("readonly secretDraft = signal('');")).toBe(true);
    expect(signalWithToken('readonly editing = signal<McpClientCredentialEdit | null>(null);')).toBe(false);
    expect(offendingLines(signalWithToken)).toEqual([]);
  });

  it('never puts a token into a built string such as a URL', () => {
    expect(TOKEN_INTERPOLATION.test('`/x?token=${token}`')).toBe(true);
    expect(TOKEN_INTERPOLATION.test('`/x?key=${secret}`')).toBe(true);
    expect(TOKEN_INTERPOLATION.test('`${base}/${SECRET_SEGMENT}`')).toBe(false);
    expect(offendingLines((line) => TOKEN_INTERPOLATION.test(line))).toEqual([]);
  });

  it('never binds the value of a password field, so only the field holds the typed token, and asks for a new secret (no autofill of a saved one)', () => {
    const offenders = entrySources().flatMap((path) =>
      [...readFileSync(path, 'utf8').matchAll(PASSWORD_INPUT)]
        .map((match) => match[0])
        .filter((input) => BOUND_VALUE.test(input) || !input.includes('autocomplete="new-password"'))
        .map((input) => `${toPosix(relative(UI_ROOT, path))}: ${input.replace(/\s+/g, ' ')}`),
    );

    expect(offenders).toEqual([]);
  });
});
