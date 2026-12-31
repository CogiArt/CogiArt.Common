// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { readFileSync } from 'fs';
import { dirname, join, resolve } from 'path';
import { fileURLToPath } from 'url';
import { THEME_OPTIONS } from '../theme';
import { contrast, declarationsOf, readThemes, resolveColour, ROOT_THEME, scssVariables, themeBlocks } from './theme-colours.testing';

const STYLES = resolve(dirname(fileURLToPath(import.meta.url)), '..', 'core', 'styles', 'standard-styles');
const THEMES_FILE = join(STYLES, 'color-themes.scss');
const COLORS_FILE = join(STYLES, 'colors.scss');
const HIGH_CONTRAST_THEME = 'high-contrast';
const MINIMUM_RATIO = 3;
const HIGH_CONTRAST_MINIMUM_RATIO = 4.5;
const FOREGROUND = '--onAccent';
const BACKGROUNDS: readonly string[] = ['--primaryActionColor', '--primaryActionHoverColor'];
const NON_TEXT_MINIMUM_RATIO = 3;
const CONTROLS_FILE = join(STYLES, 'standard-controls.scss');
const TOKENS_FILE = join(STYLES, 'standard-tokens.scss');
const ROLE_TOKENS_FILE = join(STYLES, 'kc-role-tokens.scss');
const FIELD_BACKGROUND = '--standartTextBackground';
const CARD_BACKGROUND = '--backgroundColorCard';
const HOVER_BACKGROUND = '--backgroundColorHover';
const FIELD_BORDER = '--inputBorderColor';
const WINDOW_BACKGROUND = '--backgroundColorWindow';
const FIELD_TEXT = '--standartTextColor';
const FOCUS_RING = '--colorFocus';
const TEXT_MINIMUM_RATIO = 4.5;
const SELECT_ARROW = '--controlArrowColor';
const SELECT_ARROW_IMAGE = '--selectArrowImage';
const ROLE_STRIPES: readonly string[] = ['--kcRoleStripeListen', '--kcRoleStripeWrite', '--kcRoleStripeConduct', '--kcRoleStripeResearch'];
const LINK_COLOURS: readonly string[] = ['--bs-link-color', '--bs-link-hover-color'];
const LINK_BACKGROUNDS: readonly string[] = [CARD_BACKGROUND, '--backgroundColorWorkplace', '--backgroundColorSubCards'];
const FIELD_PAIRS: readonly (readonly [string, string])[] = [
  [SELECT_ARROW, FIELD_BACKGROUND],
  [FIELD_BORDER, FIELD_BACKGROUND],
  [FIELD_BORDER, CARD_BACKGROUND],
];

describe('the native controls follow a dark theme', () => {
  const scss = readFileSync(THEMES_FILE, 'utf8');
  const body = (theme: string): string => new RegExp(`^:root\\[data-theme="${theme}"\\]\\s*\\{([\\s\\S]*?)^\\}`, 'm').exec(scss)?.[1] ?? '';

  it.each(['dark', 'oled', 'dimmed'])('declares the dark colour scheme in the %s theme, so scrollbars and menus are dark', (theme) => {
    expect(body(theme)).toMatch(/color-scheme:\s*dark;/);
  });

  it.each(['high-contrast', 'blue', 'warm', 'klacks'])('keeps the %s theme light', (theme) => {
    expect(body(theme)).not.toMatch(/color-scheme:\s*dark;/);
  });
});

describe('contrast of the primary action colours in every theme', () => {
  const blocks = themeBlocks(readThemes(STYLES));
  const variables = scssVariables(readFileSync(COLORS_FILE, 'utf8'));
  const root = blocks.get(ROOT_THEME) ?? new Map<string, string>();

  it('computes the WCAG ratio', () => {
    expect(contrast('#ffffff', '#000000')).toBeCloseTo(21, 5);
    expect(contrast('#ffffff', '#6993ff')).toBeCloseTo(2.91, 2);
  });

  it('reads a block for every theme of THEME_OPTIONS', () => {
    expect([...blocks.keys()].sort()).toEqual(THEME_OPTIONS.map((option) => option.value).sort());
  });

  it('defines both primary action colours in every theme block itself', () => {
    const missing = [...blocks].flatMap(([theme, declarations]) =>
      BACKGROUNDS.filter((name) => !declarations.has(name)).map((name) => `${theme}: ${name}`),
    );
    expect(missing).toEqual([]);
  });

  it('keeps the accent foreground readable on the primary action colours (3:1, high contrast 4.5:1)', () => {
    const failures = [...blocks].flatMap(([theme, declarations]) => {
      const minimum = theme === HIGH_CONTRAST_THEME ? HIGH_CONTRAST_MINIMUM_RATIO : MINIMUM_RATIO;
      const foreground = resolveColour(FOREGROUND, declarations, root, variables);
      return BACKGROUNDS.map((name) => ({ name, ratio: contrast(foreground, resolveColour(name, declarations, root, variables)) }))
        .filter(({ ratio }) => ratio < minimum)
        .map(({ name, ratio }) => `${theme}: ${FOREGROUND} on ${name} is ${ratio.toFixed(2)}:1, needs ${minimum}:1`);
    });
    expect(failures).toEqual([]);
  });
});

describe('the form fields stay visible in every theme (WCAG 1.4.11, 3:1 for non-text parts)', () => {
  const blocks = themeBlocks(readThemes(STYLES));
  const variables = scssVariables(readFileSync(COLORS_FILE, 'utf8'));
  const root = blocks.get(ROOT_THEME) ?? new Map<string, string>();
  const controls = readFileSync(CONTROLS_FILE, 'utf8');
  const tokens = declarationsOf(readFileSync(TOKENS_FILE, 'utf8'));

  it('draws the select arrow from the arrow colour token, not from a fixed image', () => {
    expect(tokens.get(SELECT_ARROW_IMAGE) ?? '').toContain(`var(${SELECT_ARROW})`);
    expect(tokens.get(SELECT_ARROW_IMAGE) ?? '').not.toMatch(/url\(|#[0-9a-f]{3,8}\b/i);
    expect(controls).toMatch(new RegExp(`select\\.form-select\\s*\\{[^}]*--bs-form-select-bg-img:\\s*var\\(${SELECT_ARROW_IMAGE}\\)`));
  });

  it('gives text fields and selects the field border token', () => {
    expect(controls).toMatch(
      new RegExp(`select\\.form-select,\\s*input\\.form-select\\s*\\{[^}]*border-color:\\s*var\\(${FIELD_BORDER}\\)`),
    );
  });

  // Deliberate exception: selects inside settings cards take the fine card rim (styles of the settings card body), matching the
  // approved look; the global field border below stays at 3:1.
  it('keeps the select arrow and the field border at 3:1 against the field and the card', () => {
    const failures = [...blocks].flatMap(([theme, declarations]) =>
      FIELD_PAIRS.map(([foreground, background]) => ({
        foreground,
        background,
        ratio: contrast(
          resolveColour(foreground, declarations, root, variables),
          resolveColour(background, declarations, root, variables),
        ),
      }))
        .filter(({ ratio }) => ratio < NON_TEXT_MINIMUM_RATIO)
        .map(
          ({ foreground, background, ratio }) =>
            `${theme}: ${foreground} on ${background} is ${ratio.toFixed(2)}:1, needs ${NON_TEXT_MINIMUM_RATIO}:1`,
        ),
    );
    expect(failures).toEqual([]);
  });
});

describe('the role stripes of the bar stay visible in every theme (WCAG 1.4.11, 3:1 against the card and the hover background of the circle)', () => {
  const blocks = themeBlocks(readThemes(STYLES));
  const variables = scssVariables(readFileSync(COLORS_FILE, 'utf8'));
  const tokens = declarationsOf(readFileSync(TOKENS_FILE, 'utf8'));
  const root = new Map([...tokens, ...(blocks.get(ROOT_THEME) ?? new Map<string, string>())]);

  it('declares the stripe tokens of all app roles as aliases in the root role tokens', () => {
    expect(ROLE_STRIPES.filter((name) => !declarationsOf(readFileSync(ROLE_TOKENS_FILE, 'utf8')).has(name))).toEqual([]);
  });

  for (const { value: theme } of THEME_OPTIONS) {
    it(`keeps every stripe at 3:1 against the card in the ${theme} theme`, () => {
      const declarations = blocks.get(theme) ?? new Map<string, string>();
      const card = resolveColour(CARD_BACKGROUND, declarations, root, variables);
      const failures = ROLE_STRIPES.map((name) => ({ name, ratio: contrast(resolveColour(name, declarations, root, variables), card) }))
        .filter(({ ratio }) => ratio < NON_TEXT_MINIMUM_RATIO)
        .map(({ name, ratio }) => `${theme}: ${name} on ${CARD_BACKGROUND} is ${ratio.toFixed(2)}:1, needs ${NON_TEXT_MINIMUM_RATIO}:1`);
      expect(failures).toEqual([]);
    });

    it(`keeps every stripe at 3:1 against the hover background in the ${theme} theme`, () => {
      const declarations = blocks.get(theme) ?? new Map<string, string>();
      const hover = resolveColour(HOVER_BACKGROUND, declarations, root, variables);
      const failures = ROLE_STRIPES.map((name) => ({ name, ratio: contrast(resolveColour(name, declarations, root, variables), hover) }))
        .filter(({ ratio }) => ratio < NON_TEXT_MINIMUM_RATIO)
        .map(({ name, ratio }) => `${theme}: ${name} on ${HOVER_BACKGROUND} is ${ratio.toFixed(2)}:1, needs ${NON_TEXT_MINIMUM_RATIO}:1`);
      expect(failures).toEqual([]);
    });
  }
});

describe('the pill field of the bar stays readable and visible in every theme', () => {
  const blocks = themeBlocks(readThemes(STYLES));
  const variables = scssVariables(readFileSync(COLORS_FILE, 'utf8'));
  const tokens = declarationsOf(readFileSync(TOKENS_FILE, 'utf8'));
  const root = new Map([...tokens, ...(blocks.get(ROOT_THEME) ?? new Map<string, string>())]);
  const pairs: readonly (readonly [string, string, number])[] = [
    [FIELD_TEXT, WINDOW_BACKGROUND, TEXT_MINIMUM_RATIO],
    [FIELD_BORDER, WINDOW_BACKGROUND, NON_TEXT_MINIMUM_RATIO],
    [FIELD_BORDER, CARD_BACKGROUND, NON_TEXT_MINIMUM_RATIO],
    [FOCUS_RING, CARD_BACKGROUND, NON_TEXT_MINIMUM_RATIO],
    ...ROLE_STRIPES.map((name) => [name, WINDOW_BACKGROUND, NON_TEXT_MINIMUM_RATIO] as const),
  ];

  for (const { value: theme } of THEME_OPTIONS) {
    it(`keeps field text, field edge, focus ring and role border readable in the ${theme} theme`, () => {
      const declarations = blocks.get(theme) ?? new Map<string, string>();
      const failures = pairs
        .map(([foreground, background, minimum]) => ({
          foreground,
          background,
          minimum,
          ratio: contrast(resolveColour(foreground, declarations, root, variables), resolveColour(background, declarations, root, variables)),
        }))
        .filter(({ ratio, minimum }) => ratio < minimum)
        .map(({ foreground, background, ratio, minimum }) => `${theme}: ${foreground} on ${background} is ${ratio}:1, needs ${minimum}:1`);
      expect(failures).toEqual([]);
    });
  }
});

describe('the red error text stays readable in every theme', () => {
  const blocks = themeBlocks(readThemes(STYLES));
  const variables = scssVariables(readFileSync(COLORS_FILE, 'utf8'));
  const root = blocks.get(ROOT_THEME) ?? new Map<string, string>();
  const accents = readFileSync(join(STYLES, 'standard-bootstrap-accents.scss'), 'utf8');

  it('takes the colour of the theme instead of the fixed red of Bootstrap', () => {
    expect(accents).toMatch(/^\.text-danger \{\s*color: var\(--alertDangerText\) !important;/m);
  });

  it.each(THEME_OPTIONS.map((option) => option.value))('keeps it at 4.5:1 on the card, the page and the window in the %s theme', (theme) => {
    const declarations = blocks.get(theme) ?? new Map<string, string>();
    const text = resolveColour('--alertDangerText', declarations, root, variables);
    const failures = [CARD_BACKGROUND, WINDOW_BACKGROUND, '--backgroundColorWorkplace']
      .map((name) => ({ name, ratio: contrast(text, resolveColour(name, declarations, root, variables)) }))
      .filter(({ ratio }) => ratio < TEXT_MINIMUM_RATIO)
      .map(({ name, ratio }) => `${theme}: ${name} is ${ratio.toFixed(2)}:1`);
    expect(failures).toEqual([]);
  });
});

describe('the text links stay readable in every theme', () => {
  const blocks = themeBlocks(readThemes(STYLES));
  const variables = scssVariables(readFileSync(COLORS_FILE, 'utf8'));
  const root = blocks.get(ROOT_THEME) ?? new Map<string, string>();
  const themes = THEME_OPTIONS.map((option) => option.value);

  it.each(themes)('declares the link and hover colour in hex and rgb form in the %s theme block itself', (theme) => {
    const declarations = blocks.get(theme) ?? new Map<string, string>();
    const missing = LINK_COLOURS.flatMap((name) => [name, `${name}-rgb`]).filter((name) => !declarations.has(name));
    expect(missing).toEqual([]);
    const differing = LINK_COLOURS.filter((name) => {
      const hex = resolveColour(name, declarations, root, variables).slice(1);
      const triple = [0, 2, 4].map((start) => parseInt(hex.slice(start, start + 2), 16)).join(', ');
      return declarations.get(`${name}-rgb`) !== triple;
    });
    expect(differing).toEqual([]);
  });

  it.each(themes)('keeps the link and hover colour at 4.5:1 on the card, the page and the sub-cards in the %s theme', (theme) => {
    const declarations = blocks.get(theme) ?? new Map<string, string>();
    const failures = LINK_COLOURS.flatMap((name) =>
      LINK_BACKGROUNDS.map((background) => ({
        name,
        background,
        ratio: contrast(resolveColour(name, declarations, root, variables), resolveColour(background, declarations, root, variables)),
      })),
    )
      .filter(({ ratio }) => ratio < TEXT_MINIMUM_RATIO)
      .map(({ name, background, ratio }) => `${theme}: ${name} on ${background} is ${ratio.toFixed(2)}:1, needs ${TEXT_MINIMUM_RATIO}:1`);
    expect(failures).toEqual([]);
  });

  // Bootstrap's own backgrounds stay near white in the dark themes, where the link colours are light.
  it('gives a hovered or focused page number a background on which the link colours are measured', () => {
    const accents = readFileSync(join(STYLES, 'standard-bootstrap-accents.scss'), 'utf8');
    for (const state of ['hover', 'focus']) {
      expect(accents).toMatch(new RegExp(`^\\.pagination \\{[^}]*--bs-pagination-${state}-bg: var\\(--backgroundColorWorkplace\\);`, 'm'));
    }
  });
});
