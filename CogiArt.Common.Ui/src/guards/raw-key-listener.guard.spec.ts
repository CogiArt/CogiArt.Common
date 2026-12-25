// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * A key listener added by hand on the document or the window would keep acting in an app a frame has hidden; one bound in a
 * template or host binding does not.
 */
import { readFileSync } from 'fs';
import { dirname, relative, resolve } from 'path';
import { fileURLToPath } from 'url';
import { collectFiles } from '../testing/source-files.testing';

const SRC_ROOT = resolve(dirname(fileURLToPath(import.meta.url)), '..');
const RAW_GLOBAL_KEY_LISTENER = /\b(?:document|window|view)\??\.addEventListener\(\s*['"]key(?:down|press)/;

describe('raw key listeners (guard)', () => {
  it('adds none on the document or the window', () => {
    const files = collectFiles(SRC_ROOT, (path) => path.endsWith('.ts') && !path.endsWith('.spec.ts') && !path.endsWith('.testing.ts'));
    expect(files.filter((file) => RAW_GLOBAL_KEY_LISTENER.test(readFileSync(file, 'utf8'))).map((file) => relative(SRC_ROOT, file))).toEqual([]);
  });
});
