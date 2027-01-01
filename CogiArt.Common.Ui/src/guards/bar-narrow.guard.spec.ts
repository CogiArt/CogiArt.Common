// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { readFileSync } from 'fs';
import { dirname, join, resolve } from 'path';
import { fileURLToPath } from 'url';
import { declarationsOf } from './theme-colours.testing';

const SOURCE = resolve(dirname(fileURLToPath(import.meta.url)), '..');
const BAR_STYLES = join(SOURCE, 'bar', 'kc-bar.component.scss');
const TOKENS = join(SOURCE, 'core', 'styles', 'standard-styles', 'standard-tokens.scss');
const NARROW_QUERY = '@container (max-width: 479px) {';
const MINIMUM_TARGET_PIXELS = 32;
const TARGET_TOKEN = '--space4xl';

describe('the bar shrinks in a narrow container', () => {
  const styles = readFileSync(BAR_STYLES, 'utf8');
  const narrow = styles.slice(styles.indexOf(NARROW_QUERY));
  const tokens = declarationsOf(readFileSync(TOKENS, 'utf8'));

  it('measures its own width, so a narrow container works like a narrow window', () => {
    expect(styles).toMatch(/:host\s*\{[^}]*container-type:\s*inline-size;/);
    expect(styles).toContain(NARROW_QUERY);
    expect(styles).not.toContain('@media');
  });

  it('closes up the row and keeps the radius of a one-line pill', () => {
    expect(narrow).toMatch(/\.kc-bar-row\s*\{\s*gap:\s*var\(--space2xs\);\s*padding:\s*var\(--spaceXs\) var\(--spaceMd\);\s*border-radius:\s*var\(--kcBarRadiusNarrow\);/);
    expect(tokens.get('--kcBarRadiusNarrow')).toBe('calc(var(--controlHeight) / 2 + var(--spaceXs) + var(--borderWidthThick))');
  });

  it('keeps every click target of the bar at least 32px wide', () => {
    expect(narrow).toMatch(
      new RegExp(`\\.kc-bar-row > button:not\\(\\.kc-bar-data-button\\),\\s*\\.kc-bar-row > \\.kc-bar-role-icon,\\s*\\.kc-bar-microphone\\s*\\{[^}]*flex:\\s*none;[^}]*width:\\s*var\\(${TARGET_TOKEN}\\);`),
    );
    expect(parseInt(tokens.get(TARGET_TOKEN) ?? '0', 10)).toBeGreaterThanOrEqual(MINIMUM_TARGET_PIXELS);
  });

  it('keeps the speech notice within the one row of the client shell, and gives it a line of its own only narrow', () => {
    const hint = readFileSync(join(SOURCE, 'speech', 'input', 'kc-speech-local-unreachable-hint.component.scss'), 'utf8');

    const layout = readFileSync(join(SOURCE, 'core', 'styles', '_layout.scss'), 'utf8');

    expect(layout).toMatch(/\$shell-bar-width:\s*780px;/);
    expect(hint).not.toMatch(/clip-path|text-overflow/);
    expect(styles).toMatch(/:not\(\.kc-bar-role-icon, \.kc-bar-field, \.kc-bar-speech-line, \.kc-bar-microphone-wrap, \.kc-bar-stop\)\s*\{\s*display: none;/);
    expect(styles).toMatch(/@container \(max-width: 479px\) \{\s*\.kc-bar-row:has\(> \.kc-bar-speech-line\) \{\s*flex-wrap: wrap;/);
  });

  it('gives the field a line of its own above the commands before it gets narrower than one can write in, but not in the one-row window of the client', () => {
    expect(styles).toMatch(/\$field-min-width: 160px;/);
    expect(styles).toMatch(/@for \$count from \$stack-least-commands through \$stack-most-commands/);
    expect(styles).toMatch(
      /\.kc-bar-row-free:has\(> :nth-child\(#\{\$count\} of button, \.kc-bar-role-icon, \.kc-bar-microphone-wrap, \[kcBarFieldActions\], \[kcBarTrailing\]\)\) \{\s*flex-wrap: wrap;[\s\S]*?\.kc-bar-field\.kc-bar-field \{\s*order: -1;\s*flex: 1 0 100%;/,
    );
    expect(styles).toMatch(/\$stack-narrow: 36px 20px;\s*\$stack-wide: 42px 24px;/);
    expect(readFileSync(join(SOURCE, 'bar', 'kc-bar.component.html'), 'utf8')).toContain('[class.kc-bar-row-free]="!hosted()"');
  });

  it('narrows the inner padding of the field', () => {
    expect(narrow).toMatch(/textarea\.kc-bar-field\.kc-bar-field\s*\{\s*padding-inline:\s*var\(--spaceMd\);/);
  });
});
