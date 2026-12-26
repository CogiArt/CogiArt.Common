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

  it('shows only the button of the speech notice up to the width of the bar in the client shell, in the normal font size', () => {
    const hint = readFileSync(join(SOURCE, 'speech', 'input', 'kc-speech-local-unreachable-hint.component.scss'), 'utf8');

    const layout = readFileSync(join(SOURCE, 'core', 'styles', '_layout.scss'), 'utf8');

    expect(layout).toMatch(/\$shell-bar-width:\s*780px;/);
    expect(hint).toMatch(/@container \(max-width: #\{layout\.\$shell-bar-width\}\) \{\s*\.kc-speech-unreachable-actionable \.kc-speech-unreachable-text \{[^}]*clip-path:\s*inset\(50%\)/);
    expect(hint).toMatch(/\.kc-speech-local-unreachable-choose \{[^}]*font-size:\s*var\(--fontSizeBase\)/);
    expect(styles).toMatch(/@container \(max-width: #\{layout\.\$shell-bar-width\}\) \{\s*\.kc-bar-speech-line \{\s*min-width: 0;\s*\}\s*\.kc-bar-speech-line\.kc-bar-speech-line-action \{\s*flex: none;/);
  });

  it('narrows the inner padding of the field', () => {
    expect(narrow).toMatch(/textarea\.kc-bar-field\.kc-bar-field\s*\{\s*padding-inline:\s*var\(--spaceMd\);/);
  });
});
