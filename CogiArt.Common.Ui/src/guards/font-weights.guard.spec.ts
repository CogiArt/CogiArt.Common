// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Guard of the shipped font: every weight the library's styles use has a face with a local file, nothing comes from a foreign
 * server, and the licence text lies next to the files.
 */
import { existsSync, readFileSync } from 'fs';
import { dirname, join, resolve } from 'path';
import { fileURLToPath } from 'url';
import { collectFiles } from '../testing/source-files.testing';

const SOURCE = resolve(dirname(fileURLToPath(import.meta.url)), '..');
const STYLES = join(SOURCE, 'core', 'styles');
const FONTS = join(SOURCE, 'core', 'assets', 'fonts', 'roboto');
const WEIGHTS: readonly string[] = ['400', '500', '600', '700'];
const KEYWORDS: readonly string[] = ['normal', 'bold', 'bolder', 'inherit'];
const DECLARATION = /font-weight:\s*([^;}!]+)/g;
const FACE = /@font-face\s*\{([^}]*)\}/g;

describe('the shipped font', () => {
  const sheet = readFileSync(join(STYLES, 'standard-styles', 'kc-fonts.scss'), 'utf8');
  const faces = Array.from(sheet.matchAll(FACE), (match) => match[1]);

  it('covers every weight the library uses', () => {
    const foreign = collectFiles(SOURCE, (path) => path.endsWith('.scss')).flatMap((path) =>
      Array.from(readFileSync(path, 'utf8').matchAll(DECLARATION), (match) => match[1].trim())
        .filter((weight) => !WEIGHTS.includes(weight) && !KEYWORDS.includes(weight))
        .map((weight) => `${path}: ${weight}`),
    );

    expect(foreign).toEqual([]);
    expect([...new Set(faces.map((face) => /font-weight:\s*(\d+)/.exec(face)?.[1]))].sort()).toEqual(WEIGHTS);
  });

  it('loads every face from a file of the library', () => {
    const files = faces.map((face) => /url\("([^"]+)"\)/.exec(face)?.[1] ?? '');

    expect(files.filter((file) => !file.startsWith('../../assets/fonts/roboto/') || !existsSync(join(STYLES, 'standard-styles', file)))).toEqual([]);
    expect(sheet).not.toMatch(/https?:|\/\/fonts\./);
  });

  it('keeps the licence text next to the files', () => {
    expect(readFileSync(join(FONTS, 'OFL.txt'), 'utf8')).toContain('SIL Open Font License');
  });
});
