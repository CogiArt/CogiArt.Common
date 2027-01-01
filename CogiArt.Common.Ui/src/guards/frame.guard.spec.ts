// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Guard of the app frame: the role colours stay readable in all colour themes, and the narrow layout (header wraps, rail becomes a
 * row) is in the stylesheet, which jsdom cannot apply.
 */
import { readFileSync } from 'fs';
import { dirname, join, resolve } from 'path';
import { fileURLToPath } from 'url';
import { contrast, declarationsOf, readThemes, resolveColour, ROOT_THEME, scssVariables, themeBlocks } from './theme-colours.testing';

const SRC = resolve(dirname(fileURLToPath(import.meta.url)), '..');
const STYLES = join(SRC, 'core', 'styles', 'standard-styles');
const ROLES: readonly string[] = ['Listen', 'Write', 'Conduct'];
const TEXT_RATIO = 4.5;
const NON_TEXT_RATIO = 3;
const HEADER_BACKGROUND = '--backgroundColorHeaderNav';
const INACTIVE_ICON = '--colorInactive';

describe('the app frame', () => {
  const blocks = themeBlocks(readThemes(STYLES));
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

  it.each([...blocks.keys()])('draws the open page in a role mark at least as strong as the other icons in the %s theme', (theme) => {
    const rail = colour(HEADER_BACKGROUND, theme);
    const inactive = contrast(colour(INACTIVE_ICON, theme), rail);
    for (const role of ROLES) {
      expect(contrast(colour('--kcRoleMark' + role, theme), rail), role).toBeGreaterThanOrEqual(Math.max(inactive, NON_TEXT_RATIO));
    }
  });

  it.each([...blocks.keys()])('keeps the count of a page at 4.5:1 in the %s theme', (theme) => {
    expect(contrast(colour(HEADER_BACKGROUND, theme), colour(INACTIVE_ICON, theme))).toBeGreaterThanOrEqual(TEXT_RATIO);
  });

  it('draws the count of a page in the two rail colours, ringed by the rail, and never faded on hover', () => {
    const pill = /\.kc-frame-nav-count \{([^}]*)\}/.exec(stylesheet)?.[1] ?? '';

    expect(pill).toContain('background-color: var(--colorInactive);');
    expect(pill).toContain('color: var(--backgroundColorHeaderNav);');
    expect(pill).toContain('box-shadow: 0 0 0 var(--borderWidthThick) var(--backgroundColorHeaderNav);');
    expect(stylesheet).toMatch(/\.kc-frame-nav-link:has\(\.kc-frame-nav-count\):hover \{\s*opacity:\s*1;/);
  });

  it('gives the bell and its count no colour of their own for a problem: the head looks the same in every app', () => {
    expect(stylesheet).not.toContain('kc-frame-bell-problem');
  });

  it('keeps every role colour in the token file an app with its own global styles can take', () => {
    const roleFile = declarationsOf(readFileSync(join(STYLES, 'kc-role-tokens.scss'), 'utf8'));
    for (const role of ROLES) {
      for (const kind of ['Fill', 'Stripe', 'Mark']) expect(roleFile.has('--kcRole' + kind + role), kind + role).toBe(true);
    }
    expect(roleFile.has('--kcRoleFillText')).toBe(true);
    for (const file of ['standard-tokens.scss', 'color-themes.scss']) {
      const source = readFileSync(join(STYLES, file), 'utf8');
      expect(source, file).not.toMatch(/--kcRole(?:Fill|Stripe|Mark)\w*\s*:/);
      expect(source, file).toContain('@use "kc-role-tokens.scss";');
    }
  });

  it('colours the icons of the app in the rail with the inactive and the role colour', () => {
    expect(stylesheet).toContain('--iconStandartColor: var(--colorInactive);');
    expect(stylesheet).toContain('--iconSelectedColor: var(--kcFrameMark);');
  });

  it('draws the ring of the logo in the full colour of the role', () => {
    expect(stylesheet).toMatch(/\.kc-frame-logo-ring \{[^}]*border:\s*var\(--borderWidthHeavy\) solid var\(--kcFrameMark\);/);
  });

  it.each([...blocks.keys()])('keeps the role colour of an app heading at 4.5:1 on the workplace and the card in the %s theme', (theme) => {
    for (const role of ROLES) {
      for (const background of ['--backgroundColorWorkplace', '--backgroundColorCard']) {
        expect(contrast(colour('--kcRoleMark' + role, theme), colour(background, theme)), `${role} on ${background}`).toBeGreaterThanOrEqual(TEXT_RATIO);
      }
    }
  });

  it('keeps the room below the main area high enough for the floating bar', () => {
    expect(stylesheet).toMatch(
      /\.kc-frame-main-bar-space\s*\{\s*padding-bottom:\s*calc\(var\(--shellPaddingBlock\) \+ var\(--kcBarDockSpace, calc\(var\(--controlHeight\) \+ 4 \* var\(--spaceMd\)\)\)\);/,
    );
    expect(stylesheet).toMatch(/\.kc-frame-main\s*\{[^}]*position:\s*relative/);
  });

  it('takes the colours of the rail icons from the inactive and the mark token', () => {
    expect(stylesheet).toMatch(/\.kc-frame-nav-link \{[^}]*color:\s*var\(--colorInactive\);/);
    expect(stylesheet).toMatch(/&\.kc-frame-nav-active \{\s*color:\s*var\(--kcFrameMark\);/);
    for (const role of ROLES) {
      expect(stylesheet).toContain(`--kcFrameMark: var(--kcRoleMark${role});`);
    }
  });

  it('draws the pale half of the open page icon stronger than the 0.3 of the other icons', () => {
    expect(stylesheet).toMatch(/\.kc-frame-nav-active ::ng-deep svg \[opacity\] \{\s*opacity:\s*0\.85;/);
  });

  it('draws the search placeholder in a text colour that stays readable', () => {
    expect(stylesheet).toMatch(/::placeholder\s*\{\s*color:\s*var\(--searchPlaceholderColor\)/);
  });

  it('puts logo, bell, sign out and search in one row on a narrow screen and lets the focus follow that order', () => {
    const narrow = stylesheet.slice(stylesheet.indexOf('@media (max-width: layout.$narrow-breakpoint)'));

    expect(narrow).toMatch(/\.kc-frame-header\s*\{[^}]*reading-flow:\s*flex-visual/);
    expect(narrow).toMatch(/\.kc-frame-search\s*\{\s*order:\s*2;\s*flex:\s*1 1 \$search-min-width;\s*min-width:\s*\$search-min-width;/);
  });

  it('keeps the bell panel inside the window: anchored to the header on a narrow screen, never taller than the window', () => {
    const narrow = stylesheet.slice(stylesheet.indexOf('@media (max-width: layout.$narrow-breakpoint)'));

    expect(stylesheet).toMatch(/max-height:\s*calc\(100dvh[^;]*;\s*overflow-y:\s*auto;/);
    expect(narrow).toMatch(/\.kc-frame-header\s*\{[^}]*position:\s*relative/);
    expect(narrow).toMatch(/\.kc-frame-bell-box\s*\{[^}]*position:\s*static/);
    expect(narrow).toMatch(/\.kc-frame-bell-panel\s*\{\s*top:[^;]*;\s*inset-inline:\s*var\(--spaceLg\) auto;\s*max-width:\s*calc\(100% - 2 \* var\(--spaceLg\)\)/);
    expect(narrow).toMatch(/:not\(:has\(\.kc-frame-search\)\) \.kc-frame-bell-panel\s*\{[^}]*inset-inline:\s*auto var\(--spaceLg\)/);
  });

  it('wraps the header and turns the rail into a row below the narrow breakpoint', () => {
    const narrow = stylesheet.slice(stylesheet.indexOf('@media (max-width: layout.$narrow-breakpoint)'));

    expect(narrow).toMatch(/\.kc-frame-header\s*\{[^}]*flex-wrap:\s*wrap/);
    expect(narrow).toMatch(/\.kc-frame-nav\s*\{[^}]*flex-direction:\s*row/);
  });

  it('makes the page lower by the bar a frame outside draws, so that only the page scrolls', () => {
    expect(stylesheet).toMatch(/\.kc-frame\.kc-frame-outside\s*\{[^}]*\.kc-frame-main\s*\{\s*height:\s*calc\(100% - var\(--kcOuterBarHeight, 0px\)\);/);
  });

  it('mirrors the way back in a right-to-left language', () => {
    expect(stylesheet).toMatch(/\.kc-frame-nav-back svg:dir\(rtl\)\s*\{[^}]*scaleX\(-1\)/);
  });
});
