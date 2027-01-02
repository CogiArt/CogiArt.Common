// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { globSync, readFileSync } from 'fs';
import { dirname, join } from 'path';
import { fileURLToPath } from 'url';
import { describe, expect, it } from 'vitest';

const ROOT = join(dirname(fileURLToPath(import.meta.url)), '..');
const FOOT = 'class="modal-footer"';
const HOST_DISPLAY = /:host\s*\{[^}]*\bdisplay\s*:/;

// standard-modal.scss lays a dialog out so that only its body scrolls; a display of the dialog itself beats that rule and a low window
// then cuts the buttons off.
describe('the dialogs', () => {
  const sheets = globSync('**/*.component.html', { cwd: ROOT })
    .filter((file) => readFileSync(join(ROOT, file), 'utf8').includes(FOOT))
    .map((file) => file.replace(/html$/, 'scss'));

  it('are found', () => expect(sheets.length).toBeGreaterThan(5));

  it.each(sheets)('leave their layout to the shared dialog style: %s', (sheet) => {
    expect(readFileSync(join(ROOT, sheet), 'utf8')).not.toMatch(HOST_DISPLAY);
  });
});
