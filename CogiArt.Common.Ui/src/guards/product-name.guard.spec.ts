// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { readFileSync } from 'fs';
import { dirname, join, relative, resolve } from 'path';
import { fileURLToPath } from 'url';
import { BUILD_OUTPUT_FOLDERS, collectFiles } from '../testing/source-files.testing';

const UI_ROOT = resolve(dirname(fileURLToPath(import.meta.url)), '..', '..');
const PRODUCT_NAMES = /\b(Auditus|Dictor|Ratio|Dodi|Klacksy)\b/;
const STAMP_PATH = join(UI_ROOT, '..', 'rename', 'rename-stamp.json');
const SCANNED_EXTENSIONS: readonly string[] = ['.ts', '.html', '.scss', '.json'];
const EXEMPT_SUFFIXES: readonly string[] = ['.spec.ts', '.testing.ts'];
const SKIPPED: readonly string[] = [...BUILD_OUTPUT_FOLDERS, 'testing', 'guards'];
const BAR_PRODUCT_NAME = /\bIanus\b/;
const BAR_NAME_FILES: readonly string[] = ['src/bar/i18n/de.json', 'src/bar/i18n/en.json', 'src/bar/i18n/fr.json', 'src/bar/i18n/it.json'];
const toPosix = (value: string): string => value.split('\\').join('/');

describe('product names', () => {
  it('never names an including app in library code, templates, styles or texts', () => {
    const offenders = collectFiles(
      join(UI_ROOT, 'src'),
      (path) => SCANNED_EXTENSIONS.some((ext) => path.endsWith(ext)) && !EXEMPT_SUFFIXES.some((suffix) => path.endsWith(suffix)),
      SKIPPED,
    )
      .filter((path) => PRODUCT_NAMES.test(readFileSync(path, 'utf8')))
      .map((path) => toPosix(relative(UI_ROOT, path)));

    expect(offenders).toEqual([]);
  });

  it('allows the bar name only in the texts of the bar', () => {
    const sourceFiles = collectFiles(
      join(UI_ROOT, 'src'),
      (path) => SCANNED_EXTENSIONS.some((ext) => path.endsWith(ext)) && !EXEMPT_SUFFIXES.some((suffix) => path.endsWith(suffix)),
      SKIPPED,
    );
    const namingFiles = sourceFiles
      .filter((path) => BAR_PRODUCT_NAME.test(readFileSync(path, 'utf8')))
      .map((path) => toPosix(relative(UI_ROOT, path)))
      .sort();

    expect(namingFiles).toEqual([...BAR_NAME_FILES]);
  });

  it('never uses a retired name in library code, templates, styles or texts', () => {
    const retired = (JSON.parse(readFileSync(STAMP_PATH, 'utf8')) as { retired?: string[] }).retired ?? [];
    expect(retired.length).toBeGreaterThan(0);
    const retiredNames = new RegExp('\\b(' + retired.join('|') + ')\\b', 'i');
    const offenders = collectFiles(
      join(UI_ROOT, 'src'),
      (path) => SCANNED_EXTENSIONS.some((ext) => path.endsWith(ext)),
      BUILD_OUTPUT_FOLDERS,
    )
      .filter((path) => retiredNames.test(readFileSync(path, 'utf8')))
      .map((path) => toPosix(relative(UI_ROOT, path)));

    expect(offenders).toEqual([]);
  });
});
