// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { readFileSync } from 'fs';
import { dirname, join, resolve } from 'path';
import { fileURLToPath } from 'url';
import { THEME_OPTIONS } from '../theme';

const STYLES = resolve(dirname(fileURLToPath(import.meta.url)), '..', 'core', 'styles', 'standard-styles');
const THEMES_FILE = join(STYLES, 'color-themes.scss');
const COLORS_FILE = join(STYLES, 'colors.scss');
const ROOT_THEME = 'light';
const HIGH_CONTRAST_THEME = 'high-contrast';
const MINIMUM_RATIO = 3;
const HIGH_CONTRAST_MINIMUM_RATIO = 4.5;
const FOREGROUND = '--onAccent';
const BACKGROUNDS: readonly string[] = ['--primaryActionColor', '--primaryActionHoverColor'];
const MAX_REFERENCE_DEPTH = 10;
const NON_TEXT_MINIMUM_RATIO = 3;
const CONTROLS_FILE = join(STYLES, 'standard-controls.scss');
const TOKENS_FILE = join(STYLES, 'standard-tokens.scss');
const FIELD_BACKGROUND = '--standartTextBackground';
const CARD_BACKGROUND = '--backgroundColorCard';
const HOVER_BACKGROUND = '--backgroundColorHover';
const FIELD_BORDER = '--inputBorderColor';
const SELECT_ARROW = '--controlArrowColor';
const SELECT_ARROW_IMAGE = '--selectArrowImage';
const ROLE_STRIPES: readonly string[] = ['--kcRoleStripeListen', '--kcRoleStripeWrite', '--kcRoleStripeConduct'];
const NAMED_COLOURS: ReadonlyMap<string, string> = new Map([
  ['white', '#ffffff'],
  ['black', '#000000'],
]);
const FIELD_PAIRS: readonly (readonly [string, string])[] = [
  [SELECT_ARROW, FIELD_BACKGROUND],
  [FIELD_BORDER, FIELD_BACKGROUND],
  [FIELD_BORDER, CARD_BACKGROUND],
];

type Declarations = ReadonlyMap<string, string>;

const declarationsOf = (body: string): Map<string, string> =>
  new Map(Array.from(body.matchAll(/(--[\w-]+)\s*:\s*([^;]+);/g), (match) => [match[1], match[2].trim()]));

const themeBlocks = (scss: string): Map<string, Declarations> => {
  const blocks = new Map<string, Declarations>();
  for (const match of scss.matchAll(/^:root(?:\[data-theme="([\w-]+)"\])?\s*\{([\s\S]*?)^\}/gm)) {
    blocks.set(match[1] ?? ROOT_THEME, declarationsOf(match[2]));
  }
  return blocks;
};

const scssVariables = (scss: string): Map<string, string> =>
  new Map(Array.from(scss.matchAll(/^\$([\w-]+)\s*:\s*([^;]+);/gm), (match) => [match[1], match[2].trim()]));

const resolveColour = (
  name: string,
  theme: Declarations,
  root: Declarations,
  variables: ReadonlyMap<string, string>,
): string => {
  let value = theme.get(name) ?? root.get(name);
  value = value === undefined ? value : (NAMED_COLOURS.get(value) ?? value);
  for (let depth = 0; value !== undefined && depth < MAX_REFERENCE_DEPTH; depth++) {
    const reference = /^var\((--[\w-]+)\)$/.exec(value);
    const interpolation = /^#\{colors\.\$([\w-]+)\}$/.exec(value);
    if (reference) {
      value = theme.get(reference[1]) ?? root.get(reference[1]);
      value = value === undefined ? value : (NAMED_COLOURS.get(value) ?? value);
    } else if (interpolation) {
      value = variables.get(interpolation[1]);
    } else {
      break;
    }
  }
  if (value === undefined || !/^#([0-9a-f]{3}|[0-9a-f]{6})$/i.test(value)) {
    throw new Error(`${name} does not resolve to a hex colour (${value ?? 'undefined'})`);
  }
  return value;
};

const channel = (value: number): number => {
  const scaled = value / 255;
  return scaled <= 0.03928 ? scaled / 12.92 : ((scaled + 0.055) / 1.055) ** 2.4;
};

const luminance = (hex: string): number => {
  const digits = hex.length === 4 ? Array.from(hex.slice(1), (digit) => digit + digit).join('') : hex.slice(1);
  const [red, green, blue] = [0, 2, 4].map((start) => channel(parseInt(digits.slice(start, start + 2), 16)));
  return 0.2126 * red + 0.7152 * green + 0.0722 * blue;
};

const contrast = (first: string, second: string): number => {
  const [lighter, darker] = [luminance(first), luminance(second)].sort((a, b) => b - a);
  return (lighter + 0.05) / (darker + 0.05);
};

describe('contrast of the primary action colours in every theme', () => {
  const blocks = themeBlocks(readFileSync(THEMES_FILE, 'utf8'));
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
  const blocks = themeBlocks(readFileSync(THEMES_FILE, 'utf8'));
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
  const blocks = themeBlocks(readFileSync(THEMES_FILE, 'utf8'));
  const variables = scssVariables(readFileSync(COLORS_FILE, 'utf8'));
  const tokens = declarationsOf(readFileSync(TOKENS_FILE, 'utf8'));
  const root = new Map([...tokens, ...(blocks.get(ROOT_THEME) ?? new Map<string, string>())]);

  it('declares the three stripe tokens as aliases in the root tokens', () => {
    expect(ROLE_STRIPES.filter((name) => !tokens.has(name))).toEqual([]);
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
