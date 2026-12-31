// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Shared guard for every app: each text colour token of the themes keeps the WCAG AA contrast (4.5:1) against the workplace, the card and
 * the form field background in every theme, the red of errors also on the sub-cards; a token may be exempt only through the named, shrink-only exemption list below.
 */
import { readdirSync, readFileSync } from 'fs';
import { dirname, join, resolve } from 'path';
import { fileURLToPath } from 'url';
import { contrast, readThemes, resolveColour, ROOT_THEME, scssVariables, themeBlocks } from './theme-colours.testing';

const SRC_ROOT = resolve(dirname(fileURLToPath(import.meta.url)), '..');
const STYLES = join(SRC_ROOT, 'core', 'styles', 'standard-styles');
const THEMES_FILE = join(STYLES, 'color-themes.scss');
const COLORS_FILE = join(STYLES, 'colors.scss');
const AA_TEXT_RATIO = 4.5;
const FRAME_STYLESHEET = join(SRC_ROOT, 'frame', 'kc-app-frame.component.scss');
const LIST_SEARCH_STYLESHEET = join(STYLES, 'standard-search-input.scss');
const HEADER_BACKGROUND = '--backgroundColorHeaderNav';
const FIELD_BACKGROUND = '--standartTextBackground';
const GREY_FIELD_BACKGROUND = '--standartTextBackgroundReadOnly';
const WORKPLACE_BACKGROUND = '--backgroundColorWorkplace';
const SUB_CARD_BACKGROUND = '--backgroundColorSubCards';
/** Small text that stands on a tinted ground, where the pale text colours are not readable. */
const TINTED_GROUNDS: readonly string[] = [SUB_CARD_BACKGROUND, '--backgroundColorHover'];
const TEXT_ON_TINTED_GROUND: readonly (readonly [string, string])[] = [
  [join('overview', 'kc-overview-list.component.scss'), 'row-time'],
  [join('bar', 'kc-bar.component.scss'), 'kc-bar-chip-note'],
  [join('speech', 'microphone', 'speech-microphone-test-card.component.scss'), 'result.empty'],
  [join('bar', 'chat', 'kc-chat-line.component.scss'), 'kc-chat-time'],
];
const GREY_FIELD_THEMES: readonly string[] = [ROOT_THEME, 'klacks'];
const SOURCE_EXTENSIONS = /\.(scss|css|ts|html)$/;
const TEXT_TOKENS: readonly string[] = [
  '--colorLabel',
  '--colorHeadline',
  '--colorWorkplaceHeadline',
  '--standartTextColor',
  '--colorLink',
  '--colorInvalid',
  '--colorInactive',
  '--searchPlaceholderColor',
  '--colorPlaceholder',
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
  const blocks = themeBlocks(readThemes(STYLES));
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

  // Not on the hover ground: in the dark theme only a red that is nearly white could be read there.
  it.each([...blocks.keys()])('keeps the red of errors at 4.5:1 on the sub-cards in the %s theme', (theme) => {
    const declarations = blocks.get(theme) ?? root;
    const [red, ground] = ['--colorInvalid', SUB_CARD_BACKGROUND].map((name) => resolveColour(name, declarations, root, variables));
    expect(contrast(red, ground)).toBeGreaterThanOrEqual(AA_TEXT_RATIO);
  });

  it.each(TEXT_ON_TINTED_GROUND)('keeps the text on a tinted ground at 4.5:1 in every theme (%s, .%s)', (file, name) => {
    const rule = new RegExp(`^\\.${name.replace('.', String.raw`\.`)} \\{[^}]*?\\n  color: var\\((--[\\w-]+)\\);`, 'm');
    const token = rule.exec(readFileSync(join(SRC_ROOT, file), 'utf8').replaceAll('\r\n', '\n'))?.[1] ?? '';
    const failures = [...blocks].flatMap(([theme, declarations]) =>
      TINTED_GROUNDS.map((ground) => ({
        ground,
        ratio: contrast(resolveColour(token, declarations, root, variables), resolveColour(ground, declarations, root, variables)),
      }))
        .filter(({ ratio }) => ratio < AA_TEXT_RATIO)
        .map(({ ground, ratio }) => `${theme}: ${token} on ${ground} is ${ratio.toFixed(2)}:1, needs ${AA_TEXT_RATIO}:1`),
    );
    expect(failures).toEqual([]);
  });

  const headerSearchPlaceholder = (): string =>
    /\.kc-frame-search \{[\s\S]*?input::placeholder \{\s*color: var\((--[\w-]+)\);/.exec(readFileSync(FRAME_STYLESHEET, 'utf8'))?.[1] ?? '';
  const listSearchPlaceholder = (): string =>
    /\.container-search ::placeholder \{[^}]*?color: var\((--[\w-]+)\);/.exec(readFileSync(LIST_SEARCH_STYLESHEET, 'utf8'))?.[1] ?? '';
  const placeholderFailures = (theme: string, backgrounds: readonly string[], token = headerSearchPlaceholder()): string[] => {
    const declarations = blocks.get(theme) ?? root;
    const colour = resolveColour(token, declarations, root, variables);
    return backgrounds.flatMap((background) => {
      const ratio = contrast(colour, resolveColour(background, declarations, root, variables));
      return ratio < AA_TEXT_RATIO ? [`${theme}: placeholder on ${background} is ${ratio.toFixed(2)}:1, needs ${AA_TEXT_RATIO}:1`] : [];
    });
  };

  for (const theme of blocks.keys()) {
    it(`keeps the search placeholder of the header at ${AA_TEXT_RATIO}:1 on the field and the header in the ${theme} theme`, () => {
      expect(placeholderFailures(theme, [FIELD_BACKGROUND, HEADER_BACKGROUND, WORKPLACE_BACKGROUND])).toEqual([]);
    });
  }

  it.each(GREY_FIELD_THEMES)('keeps the search placeholder of the header at 4.5:1 also on the grey field background in the %s theme', (theme) => {
    expect(placeholderFailures(theme, [GREY_FIELD_BACKGROUND])).toEqual([]);
  });

  for (const theme of blocks.keys()) {
    it(`keeps the placeholder of a list search at ${AA_TEXT_RATIO}:1 on the field, the card and the workplace in the ${theme} theme`, () => {
      expect(placeholderFailures(theme, BACKGROUND_TOKENS, listSearchPlaceholder())).toEqual([]);
    });
  }

  it.each(GREY_FIELD_THEMES)('keeps the placeholder of a list search at 4.5:1 also on the grey field background in the %s theme', (theme) => {
    expect(placeholderFailures(theme, [GREY_FIELD_BACKGROUND], listSearchPlaceholder())).toEqual([]);
  });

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
