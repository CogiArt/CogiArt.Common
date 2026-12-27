// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Guard of the looks every app shares: the global classes exist once, the global stylesheet includes them, the buttons take the
 * colour of the role and the cards of every page lie in one grid.
 */
import { readFileSync } from 'fs';
import { dirname, join, resolve } from 'path';
import { fileURLToPath } from 'url';

const SRC = resolve(dirname(fileURLToPath(import.meta.url)), '..');
const read = (...path: string[]): string => readFileSync(join(SRC, ...path), 'utf8');
const STYLES = ['core', 'styles', 'standard-styles'];

describe('the looks every app shares', () => {
  const shared = read(...STYLES, 'kc-shared-looks.scss');

  it('is part of the global stylesheet', () => {
    expect(read('core', 'styles', 'kc-global.scss')).toContain('@use "standard-styles/kc-shared-looks.scss";');
  });

  it.each(['.note-grid', '.card-grid', '.note-todo', '.note-todo-label', '.note-excerpt', '.bell-list', '.bell-kind', '.bell-empty'])(
    'defines %s',
    (name) => {
      expect(shared).toMatch(new RegExp('\\' + name + '(?![\\w-])'));
    },
  );

  it('defines the chip that waits for the owner beside the chip', () => {
    expect(read(...STYLES, 'standard-chip.scss')).toMatch(/\.chip\.chip-attention \{/);
  });

  it('lays cards out in one grid of 380px columns', () => {
    expect(read('core', 'styles', '_page.scss')).toMatch(/repeat\(auto-fill, minmax\(min\(100%, 380px\), 1fr\)\)/);
    expect(shared).toContain('@include page.card-grid;');
    expect(read('llm', 'page', 'kc-llm-settings-section', 'kc-llm-settings-section.component.scss')).toContain('@include page.card-grid;');
  });

  it('keeps every card of the grid equally wide, whatever class a card carries', () => {
    expect(read('core', 'styles', '_page.scss')).toMatch(/@mixin card-grid \{[^@]*> \* \{\s*margin-inline: 0 !important;/);
  });

  it('knows one wider card, of two columns, only where the grid has two', () => {
    const page = read('core', 'styles', '_page.scss');
    const gap = Number(/--spaceLg:\s*(\d+)px/.exec(read(...STYLES, 'standard-tokens.scss'))?.[1]);

    expect(shared).toMatch(/\.container-setting-double \{\s*@include page\.card-double;/);
    expect(page).toContain('container: kc-card-grid / inline-size;');
    expect(page).toMatch(new RegExp(`@container kc-card-grid \\(min-width: ${2 * 380 + gap}px\\) \\{\\s*grid-column: span 2;`));
  });

  it.each(['standard-search-input.scss', 'standard-button.scss', 'modal-buttons.scss', 'standard-bootstrap-accents.scss'])(
    'paints the filled buttons of %s in the colour of the role, not in the primary or accent colour',
    (file) => {
      expect(read(...STYLES, file)).not.toMatch(/(?:background-color|--bs-btn(?:-hover|-active|-disabled)?-bg):\s*var\(--(?:primaryAction|accent)/);
    },
  );

  it('brings an app with its own tokens everything in one file, which itself defines no token but the search placeholder', () => {
    const adopt = read(...STYLES, 'kc-adopt.scss');

    for (const file of ['kc-role-tokens', 'kc-action-tokens', 'standard-search-input', 'standard-button', 'standard-chip', 'kc-shared-looks']) {
      expect(adopt).toContain(`@use "${file}.scss";`);
    }
    expect([...adopt.matchAll(/^\s*(--[\w-]+)\s*:/gm)].map((match) => match[1])).toEqual(['--searchPlaceholderColor']);
    expect(read(...STYLES, 'standard-tokens.scss')).toContain('@use "kc-action-tokens.scss";');
  });
});
