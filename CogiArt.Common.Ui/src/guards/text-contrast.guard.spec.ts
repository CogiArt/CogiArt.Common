// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Shared guard for every app: each text colour token of the themes keeps the WCAG AA contrast (4.5:1) against the workplace, the card and
 * the form field background in every theme; a token may be exempt only through the named, shrink-only exemption list below.
 */
import { readdirSync, readFileSync } from 'fs';
import { dirname, join, resolve } from 'path';
import { fileURLToPath } from 'url';
import { contrast, resolveColour, ROOT_THEME, scssVariables, themeBlocks } from './theme-colours.testing';

const SRC_ROOT = resolve(dirname(fileURLToPath(import.meta.url)), '..');
const STYLES = join(SRC_ROOT, 'core', 'styles', 'standard-styles');
const THEMES_FILE = join(STYLES, 'color-themes.scss');
const COLORS_FILE = join(STYLES, 'colors.scss');
const AA_TEXT_RATIO = 4.5;
const SOURCE_EXTENSIONS = /\.(scss|css|ts|html)$/;
const TEXT_TOKENS: readonly string[] = [
  '--colorLabel',
  '--colorHeadline',
  '--colorWorkplaceHeadline',
  '--standartTextColor',
  '--colorLink',
  '--colorInvalid',
  '--colorInactive',
];
const BACKGROUND_TOKENS: readonly string[] = ['--backgroundColorWorkplace', '--backgroundColorCard', '--standartTextBackground'];
const EXEMPT_TOKENS: ReadonlyMap<string, string> = new Map([
  ['--colorSubHeadline', 'pale decorative caption token; no stylesheet or component may use it for text'],
]);

const sourceFiles = (folder: string): string[] =>
  readdirSync(folder, { withFileTypes: true }).flatMap((entry) => {
    const path = join(folder, entry.name);
    if (entry.isDirectory()) return sourceFiles(path);
    return SOURCE_EXTENSIONS.test(entry.name) ? [path] : [];
  });

describe('text contrast of the colour themes (shared guard)', () => {
  const blocks = themeBlocks(readFileSync(THEMES_FILE, 'utf8'));
  const variables = scssVariables(readFileSync(COLORS_FILE, 'utf8'));
  const root = blocks.get(ROOT_THEME) ?? new Map<string, string>();
  const ratiosOf = (token: string, theme: string): number[] => {
    const declarations = blocks.get(theme) ?? root;
    const colour = resolveColour(token, declarations, root, variables);
    return BACKGROUND_TOKENS.map((background) => contrast(colour, resolveColour(background, declarations, root, variables)));
  };

  it('computes the WCAG ratio', () => {
    expect(contrast('#ffffff', '#000000')).toBeCloseTo(21, 5);
  });

  for (const theme of blocks.keys()) {
    it(`keeps every text token at ${AA_TEXT_RATIO}:1 on the workplace, the card and the field in the ${theme} theme`, () => {
      const failures = TEXT_TOKENS.flatMap((token) =>
        ratiosOf(token, theme).flatMap((ratio, index) =>
          ratio < AA_TEXT_RATIO ? [`${theme}: ${token} on ${BACKGROUND_TOKENS[index]} is ${ratio.toFixed(2)}:1, needs ${AA_TEXT_RATIO}:1`] : [],
        ),
      );
      expect(failures).toEqual([]);
    });
  }

  it('lists only exempt tokens that really fall below the AA ratio somewhere (shrink-only)', () => {
    const stale = [...EXEMPT_TOKENS.keys()].filter((token) =>
      [...blocks.keys()].every((theme) => ratiosOf(token, theme).every((ratio) => ratio >= AA_TEXT_RATIO)),
    );
    expect(stale).toEqual([]);
  });

  it('keeps the exempt tokens out of every stylesheet and component outside the theme definitions', () => {
    const users = sourceFiles(SRC_ROOT)
      .filter((file) => file !== THEMES_FILE && !file.endsWith('.spec.ts'))
      .filter((file) => [...EXEMPT_TOKENS.keys()].some((token) => readFileSync(file, 'utf8').includes(token)));
    expect(users).toEqual([]);
  });
});
