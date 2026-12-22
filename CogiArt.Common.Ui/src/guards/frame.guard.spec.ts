// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Guard of the app frame: the role colours stay readable in all colour themes, and the narrow layout (header wraps, rail becomes a
 * row) is in the stylesheet, which jsdom cannot apply.
 */
import { readFileSync } from 'fs';
import { dirname, join, resolve } from 'path';
import { fileURLToPath } from 'url';
import { contrast, declarationsOf, resolveColour, ROOT_THEME, scssVariables, themeBlocks } from './theme-colours.testing';

const SRC = resolve(dirname(fileURLToPath(import.meta.url)), '..');
const STYLES = join(SRC, 'core', 'styles', 'standard-styles');
const ROLES: readonly string[] = ['Listen', 'Write', 'Conduct'];
const TEXT_RATIO = 4.5;
const NON_TEXT_RATIO = 3;
const HEADER_BACKGROUND = '--backgroundColorHeaderNav';

describe('the app frame', () => {
  const blocks = themeBlocks(readFileSync(join(STYLES, 'color-themes.scss'), 'utf8'));
  const variables = scssVariables(readFileSync(join(STYLES, 'colors.scss'), 'utf8'));
  const root = new Map([...declarationsOf(readFileSync(join(STYLES, 'standard-tokens.scss'), 'utf8')), ...(blocks.get(ROOT_THEME) ?? [])]);
  const colour = (name: string, theme: string): string => resolveColour(name, blocks.get(theme) ?? root, root, variables);
  const stylesheet = readFileSync(join(SRC, 'frame', 'kc-app-frame.component.scss'), 'utf8');

  it.each([...blocks.keys()])('keeps the text on the role fills at 4.5:1 in the %s theme', (theme) => {
    for (const role of ROLES) {
      expect(contrast(colour('--kcRoleFillText', theme), colour('--kcRoleFill' + role, theme)), role).toBeGreaterThanOrEqual(TEXT_RATIO);
    }
  });

  it.each([...blocks.keys()])('keeps the role colour of the open page at 3:1 on the rail in the %s theme', (theme) => {
    for (const role of ROLES) {
      expect(contrast(colour('--kcRoleStripe' + role, theme), colour(HEADER_BACKGROUND, theme)), role).toBeGreaterThanOrEqual(NON_TEXT_RATIO);
    }
  });

  it('draws the search placeholder in a text colour that stays readable', () => {
    expect(stylesheet).toMatch(/::placeholder\s*\{\s*color:\s*var\(--colorInactive\)/);
  });

  it('wraps the header and turns the rail into a row below the narrow breakpoint', () => {
    const narrow = stylesheet.slice(stylesheet.indexOf('@media (max-width: layout.$narrow-breakpoint)'));

    expect(narrow).toMatch(/\.kc-frame-header\s*\{[^}]*flex-wrap:\s*wrap/);
    expect(narrow).toMatch(/\.kc-frame-nav\s*\{[^}]*flex-direction:\s*row/);
  });
});
