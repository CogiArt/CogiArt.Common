// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { readFileSync } from 'fs';
import { dirname, join, resolve } from 'path';
import { fileURLToPath } from 'url';

const CONTROLS_FILE = join(resolve(dirname(fileURLToPath(import.meta.url)), '..', 'core', 'styles', 'standard-styles'), 'standard-controls.scss');

describe('file inputs', () => {
  // A browser counts a file input as :read-only, so such a rule makes the button that picks a file look disabled.
  it('are left out by every rule for read-only inputs', () => {
    const selectors = readFileSync(CONTROLS_FILE, 'utf8').match(/^input[^,{\r\n]*:read-only[^,{\r\n]*/gm) ?? [];

    expect(selectors.length).toBeGreaterThan(0);
    expect(selectors.filter((selector) => !selector.includes(":not([type='file'])"))).toEqual([]);
  });
});
