// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { readFileSync } from 'fs';
import { dirname, join } from 'path';
import { fileURLToPath } from 'url';
import { compile } from 'sass';
import { beforeAll, describe, expect, it } from 'vitest';

const ROOT = join(dirname(fileURLToPath(import.meta.url)), '..', '..');
const STYLES = join(ROOT, 'src', 'core', 'styles');
const STANDARD = join(STYLES, 'standard-styles');
const FONT_AWESOME = join(ROOT, 'node_modules', '@fortawesome', 'fontawesome-svg-core', 'styles.css');

// kc-global compiles all of Bootstrap in one synchronous call: 2.6 to 3.1 s alone on an 8 core PC, past the default 5 s when a full run
// shares the cores.
const COMPILE_TIMEOUT_MS = 30_000;

const unix = (text: string): string => text.replace(/\r\n/g, '\n');

describe('the global stylesheets an app loads', () => {
  // An app has no node_modules below this library: only the two include paths the README names.
  const loadPaths = [STANDARD, join(ROOT, 'node_modules', 'bootstrap', 'scss')];

  const entries = [join(STYLES, 'kc-global.scss'), join(STANDARD, 'kc-adopt.scss')];
  const built = new Map<string, string>();

  beforeAll(() => {
    for (const file of entries) {
      built.set(file, compile(file, { loadPaths, quietDeps: true, silenceDeprecations: ['import', 'global-builtin', 'color-functions'] }).css);
    }
  }, COMPILE_TIMEOUT_MS);

  it.each(entries)('build with the include paths of an app alone and carry the icon rules: %s', (file) => {
    expect(built.get(file)).toContain('.svg-inline--fa');
  });

  it('carry the icon rules of the installed Font Awesome', () => {
    const copy = unix(readFileSync(join(STANDARD, 'kc-icons.scss'), 'utf8'));

    expect(copy.slice(copy.indexOf('*/\n') + 3)).toBe(unix(readFileSync(FONT_AWESOME, 'utf8')));
  });

  it('take no rules from a package path', () => {
    for (const file of entries) {
      expect(readFileSync(file, 'utf8')).not.toMatch(/@(?:use|import|forward)\s+"@/);
    }
  });
});
