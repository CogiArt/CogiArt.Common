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
  for (let depth = 0; value !== undefined && depth < MAX_REFERENCE_DEPTH; depth++) {
    const reference = /^var\((--[\w-]+)\)$/.exec(value);
    const interpolation = /^#\{colors\.\$([\w-]+)\}$/.exec(value);
    if (reference) {
      value = theme.get(reference[1]) ?? root.get(reference[1]);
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
