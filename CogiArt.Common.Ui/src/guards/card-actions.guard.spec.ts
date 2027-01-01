// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Guard of the commands: the filled action takes its colours from the action tokens, which are the primary action colour by default
 * and the role colour below a role class (the frame); they stay readable in every theme, and in an app of a role the edge of a
 * checked box, the slider thumb and the active mark stay visible on a card.
 */
import { readdirSync, readFileSync } from 'fs';
import { dirname, join, resolve } from 'path';
import { fileURLToPath } from 'url';
import { THEME_OPTIONS } from '../theme';
import { contrast, declarationsOf, resolveColour, ROOT_THEME, scssVariables, themeBlocks } from './theme-colours.testing';

const SRC = resolve(dirname(fileURLToPath(import.meta.url)), '..');
const STYLES = join(SRC, 'core', 'styles', 'standard-styles');
const read = (file: string): string => readFileSync(join(STYLES, file), 'utf8');
const ROLES: readonly string[] = ['Listen', 'Write', 'Conduct', 'Research'];
const FILL = '--kcActionFill';
const TEXT = '--kcActionText';
const EDGE = '--kcActionEdge';
const CARD = '--backgroundColorCard';
const NON_TEXT_RATIO = 3;
const TEXT_RATIO = 4.5;

const tokens = read('kc-action-tokens.scss');
const ruleBody = (selector: string): string => new RegExp('^' + selector + '\\s*\\{([^}]*)\\}', 'm').exec(tokens)?.[1] ?? '';
const rootTokens = new Map(
  Array.from(tokens.matchAll(/^:root\s*\{([^}]*)\}/gm)).flatMap((match) => [...declarationsOf(match[1])]),
);

describe('the filled action of a card', () => {
  const blocks = themeBlocks(read('color-themes.scss') + read('kc-role-tokens.scss'));
  const variables = scssVariables(read('colors.scss'));
  const root = new Map([...rootTokens, ...(blocks.get(ROOT_THEME) ?? [])]);

  it('is the primary action colour outside a role, with the edge of the mark', () => {
    expect([rootTokens.get(FILL), rootTokens.get(TEXT), rootTokens.get(EDGE)]).toEqual([
      'var(--primaryActionColor)',
      'var(--onAccent)',
      'var(--kcActionMark)',
    ]);
  });

  it.each(ROLES)('takes fill, text and edge from the role below the role class of %s', (role) => {
    const declarations = declarationsOf(ruleBody('\\.kc-bar-role-' + role.toLowerCase()));

    expect([declarations.get(FILL), declarations.get(TEXT), declarations.get(EDGE)]).toEqual([
      `var(--kcRoleFill${role})`,
      'var(--kcRoleFillText)',
      `var(--kcRoleStripe${role})`,
    ]);
  });

  it.each(THEME_OPTIONS.map((option) => option.value))('keeps text and edge readable in the %s theme', (theme) => {
    const declarations = blocks.get(theme) ?? root;
    const ratio = (foreground: string, background: string, scope: ReadonlyMap<string, string>): number =>
      contrast(
        resolveColour(foreground, new Map([...declarations, ...scope]), root, variables),
        resolveColour(background, new Map([...declarations, ...scope]), root, variables),
      );
    const scopes: readonly (readonly [string, ReadonlyMap<string, string>, number])[] = [
      ['default', new Map(), TEXT_RATIO],
      ...ROLES.map((role) => [role, declarationsOf(ruleBody('\\.kc-bar-role-' + role.toLowerCase())), TEXT_RATIO] as const),
    ];
    for (const [name, scope, textRatio] of scopes) {
      expect(ratio(TEXT, FILL, scope), name + ' text').toBeGreaterThanOrEqual(textRatio);
      expect(ratio(EDGE, CARD, scope), name + ' edge').toBeGreaterThanOrEqual(NON_TEXT_RATIO);
    }
  });

  it.each(THEME_OPTIONS.map((option) => option.value))('keeps checked boxes, slider thumbs and marks at 3:1 on the card in the %s theme', (theme) => {
    const declarations = blocks.get(theme) ?? root;
    for (const role of ROLES) {
      const scope = new Map([...declarations, ...declarationsOf(ruleBody('\\.kc-bar-role-' + role.toLowerCase()))]);
      for (const name of ['--kcCheckEdge', '--kcAddMark', '--kcActionMark']) {
        expect(
          contrast(resolveColour(name, scope, root, variables), resolveColour(CARD, scope, root, variables)),
          role + ' ' + name,
        ).toBeGreaterThanOrEqual(NON_TEXT_RATIO);
      }
    }
  });

  it.each(THEME_OPTIONS.map((option) => option.value))('keeps the buttons that confirm or remove readable outside a role in the %s theme', (theme) => {
    const declarations = blocks.get(theme) ?? root;
    const ratio = (foreground: string, background: string): number =>
      contrast(resolveColour(foreground, declarations, root, variables), resolveColour(background, declarations, root, variables));
    const pairs: readonly (readonly [string, string])[] = [
      ['--onAccent', '--primaryActionHoverColor'],
      ['--kcActionMark', CARD],
      ['--kcDangerMark', CARD],
      ['--onAccent', '--kcDangerFill'],
      ['--onAccent', '--kcDangerHover'],
      ['--kcDangerMark', '--standartTextBackground'],
      ['--kcDangerMark', '--backgroundColorWorkplace'],
      ['--alertDangerText', '--alertDangerBackground'],
      ['--alertSuccessText', CARD],
      ['--standartTextColor', '--standartHoverBackground'],
    ];
    expect(pairs.filter(([foreground, background]) => ratio(foreground, background) < TEXT_RATIO)).toEqual([]);
  });

  it('draws the removing buttons from the danger tokens', () => {
    const buttons = read('standard-button.scss');
    const rule = (selector: string): string => buttons.slice(buttons.indexOf(`\n${selector},`)).split('\n}')[0];

    expect(rule('.btn-danger')).toMatch(/background-color: var\(--kcDangerFill\);[\s\S]*:hover[\s\S]*background-color: var\(--kcDangerHover\);/);
    expect(rule('.btn-outline-danger')).toMatch(/\n {2}color: var\(--kcDangerMark\);[\s\S]*:hover[\s\S]*background-color: var\(--kcDangerFill\);/);
  });

  it.each([
    ['.delete-btn', 'background-color: var(--kcDangerFill);'],
    ['.cancel-btn', 'color: var(--kcDangerMark);'],
    ['  &.red-font', 'color: var(--kcDangerMark);'],
  ])('draws %s of the dialogs from the danger tokens', (selector, declaration) => {
    const buttons = read('modal-buttons.scss').replaceAll('\r\n', '\n');

    expect(buttons.split(`\n${selector} {\n`)[1]?.split('}')[0]).toContain(declaration);
  });

  it('colours an entry of every menu under the pointer and the chosen one in one place, readable in every theme and role', () => {
    const accents = read('standard-bootstrap-accents.scss').replaceAll('\r\n', '\n');
    const menu = declarationsOf(accents.split('\n.dropdown-menu,\n.selector-dropdown-menu {')[1]?.split('}')[0] ?? '');

    expect(Object.fromEntries(menu)).toEqual({
      '--bs-dropdown-link-hover-bg': 'var(--standartHoverBackground)',
      '--bs-dropdown-link-hover-color': 'var(--standartTextColor)',
      '--bs-dropdown-link-active-bg': 'var(--kcCheckFill)',
      '--bs-dropdown-link-active-color': 'var(--kcActionText)',
    });
    for (const { value: theme } of THEME_OPTIONS) {
      for (const role of [null, ...ROLES]) {
        const own = role === null ? new Map<string, string>() : declarationsOf(ruleBody('\\.kc-bar-role-' + role.toLowerCase()));
        const scope = new Map([...(blocks.get(theme) ?? root), ...own]);
        for (const state of ['hover', 'active']) {
          const colour = (part: string): string => resolveColour(menu.get(`--bs-dropdown-link-${state}-${part}`)!.slice(4, -1), scope, root, variables);
          expect(contrast(colour('color'), colour('bg')), `${theme} ${role} ${state}`).toBeGreaterThanOrEqual(TEXT_RATIO);
        }
      }
    }
    const own = readdirSync(SRC, { recursive: true, encoding: 'utf8' })
      .filter((file) => file.endsWith('.scss') && !file.endsWith('color-themes.scss') && !file.endsWith('standard-bootstrap-accents.scss'))
      .filter((file) => /var\(--standartHoverBackground\)/.test(readFileSync(join(SRC, file), 'utf8')));
    expect(own).toEqual([]);
  });

  it('draws the sign of a passed microphone check in the readable green', () => {
    const card = readFileSync(join(SRC, 'speech/microphone/speech-microphone-test-card.component.scss'), 'utf8');

    expect(card.split(".check[data-state='ok'] .check-icon {")[1]?.split('}')[0]).toContain('color: var(--alertSuccessText);');
  });

  it('keeps the edge of a red command under the pointer visible in the high-contrast theme, where its ground is the one of the card', () => {
    const declarations = blocks.get('high-contrast') ?? root;
    const colour = (name: string): string => resolveColour(name, declarations, root, variables);

    expect(contrast(colour('--alertDangerBorder'), colour('--standartTextBackground'))).toBeGreaterThanOrEqual(NON_TEXT_RATIO);
    expect(contrast(colour('--alertDangerBorder'), colour(CARD))).toBeGreaterThanOrEqual(NON_TEXT_RATIO);
  });

  it('leaves the old red to the themes and to what no text or sign is drawn with', () => {
    const users = readdirSync(SRC, { recursive: true, encoding: 'utf8' })
      .filter((file) => file.endsWith('.scss') && !file.endsWith('color-themes.scss'))
      .filter((file) => /var\(--(?:standartRedColor|dangerActionColor)\b/.test(readFileSync(join(SRC, file), 'utf8')));

    expect(users).toEqual([]);
  });

  it('brings its own ground where red stands on a hovered or a selected one, which no red is readable on in every theme', () => {
    const ground =
      /background-color: var\(--alertDangerBackground\);\s*box-shadow: inset 0 0 0 var\(--borderWidthThin\) var\(--alertDangerBorder\);\s*color: var\(--alertDangerText\);/;
    const rule = (path: string, start: RegExp): string => readFileSync(join(SRC, path), 'utf8').split(start)[1]?.split('}')[0] ?? '';

    expect(rule('core/styles/standard-styles/standard-icon-command.scss', /&\.tone-danger:hover[^{]*\{/)).toMatch(ground);
    expect(rule('mcp-client/menu/kc-mcp-client-actions-menu.component.scss', /\.actions-menu-danger:focus \{/)).toMatch(ground);
    expect(rule('app-link/about-me-card/kc-about-me-card.component.scss', /&\.failed \{/)).toMatch(
      /background-color: var\(--kcDangerFill\);\s*color: var\(--onAccent\);/,
    );
  });

  it('gives every primary button below a role class the role colour, also outside a card body', () => {
    const interior = read('standard-card-interior.scss');

    expect(interior).toMatch(/:is\(\.kc-bar-role-listen, \.kc-bar-role-write, \.kc-bar-role-conduct, \.kc-bar-role-research\) \.btn\.btn-primary/);
    expect(interior).not.toMatch(/\.btn-(danger|secondary)/);
  });

  it('draws the focus ring of the bar around every button of a card, also outside a card body and below a role class', () => {
    const interior = read('standard-card-interior.scss');
    const ring = /((?:[^{}]*:focus-visible,?\s*)+)\{([^}]*)\}/.exec(interior);

    expect(ring?.[1]).toContain('.card .btn:focus-visible');
    expect(ring?.[1]).toContain('.card-body .btn:focus-visible');
    expect(ring?.[1]).toContain(':is(.kc-bar-role-listen, .kc-bar-role-write, .kc-bar-role-conduct, .kc-bar-role-research) .btn:focus-visible');
    expect(ring?.[2]).toMatch(/outline:\s*var\(--focusRingWidth\) solid var\(--colorFocus\)/);
    expect(ring?.[2]).toMatch(/box-shadow:\s*none/);
  });

  it('makes card buttons small but leaves form submits and link buttons alone', () => {
    const interior = read('standard-card-interior.scss');

    expect(interior).toMatch(/\.card-body \.btn:not\(\[type='submit'\], \.btn-link\)\s*\{[^}]*min-height:\s*32px/);
    expect(interior).not.toMatch(/\.card-body \.btn\s*\{[^}]*min-height/);
  });

  it('draws the card edge of the library cards in the card border colour', () => {
    const page = readFileSync(join(STYLES, '..', '_page.scss'), 'utf8');

    expect(page).toMatch(/@mixin settings-card \{[^}]*border:\s*var\(--borderWidthThin\) solid var\(--cardBorderColor\)/);
  });

  it('is drawn from the action tokens by the shared card interior, also on hover', () => {
    const interior = read('standard-card-interior.scss');
    const primary = interior.slice(interior.indexOf('.card-body .btn.btn-primary'));

    expect(primary).toMatch(/background-color:\s*var\(--kcActionFill\)/);
    expect(primary).toMatch(/border-color:\s*var\(--kcActionEdge\)/);
    expect(primary).toMatch(/color:\s*var\(--kcActionText\)/);
    expect(primary).toMatch(/:hover:not\(:disabled\):not\(\.disabled\)/);
  });
});
