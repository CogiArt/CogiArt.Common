// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Test helpers that read the colour themes (color-themes.scss, colors.scss), resolve a token to its hex colour and compute the WCAG contrast ratio.
 */

import { existsSync, readFileSync } from 'fs';
import { join } from 'path';

const THEME_FILES: readonly string[] = ['color-themes.scss', 'kc-role-tokens.scss'];
const MAX_REFERENCE_DEPTH = 10;
const ROOT_THEME = 'light';
const NAMED_COLOURS: ReadonlyMap<string, string> = new Map([
  ['white', '#ffffff'],
  ['black', '#000000'],
  ['red', '#ff0000'],
]);

export { ROOT_THEME };
export type Declarations = ReadonlyMap<string, string>;

export const declarationsOf = (body: string): Map<string, string> =>
  new Map(Array.from(body.matchAll(/(--[\w-]+)\s*:\s*([^;]+);/g), (match) => [match[1], match[2].trim()]));

export const readThemes = (styles: string): string =>
  THEME_FILES.map((file) => join(styles, file))
    .filter(existsSync)
    .map((file) => readFileSync(file, 'utf8'))
    .join('\n');

export const themeBlocks = (scss: string): Map<string, Declarations> => {
  const blocks = new Map<string, Map<string, string>>();
  for (const match of scss.matchAll(/^:root(?:\[data-theme="([\w-]+)"\])?\s*\{([\s\S]*?)^\}/gm)) {
    const theme = match[1] ?? ROOT_THEME;
    blocks.set(theme, new Map([...(blocks.get(theme) ?? []), ...declarationsOf(match[2])]));
  }
  return blocks;
};

export const scssVariables = (scss: string): Map<string, string> =>
  new Map(Array.from(scss.matchAll(/^\$([\w-]+)\s*:\s*([^;]+);/gm), (match) => [match[1], match[2].trim()]));

const hexOfRgb = (value: string): string => {
  const channels = /^rgb\((\d+),\s*(\d+),\s*(\d+)\)$/.exec(value);
  return channels ? `#${channels.slice(1).map((part) => Number(part).toString(16).padStart(2, '0')).join('')}` : value;
};

export const resolveColour = (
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
  value = value === undefined ? value : hexOfRgb(value);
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

export const contrast = (first: string, second: string): number => {
  const [lighter, darker] = [luminance(first), luminance(second)].sort((a, b) => b - a);
  return (lighter + 0.05) / (darker + 0.05);
};
