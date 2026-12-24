// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { dirname, join, resolve } from 'path';
import { fileURLToPath } from 'url';
import { compile } from 'sass';
import { cascadedValue, specificityOf } from '../testing/cascade.testing';

const ROOT = resolve(dirname(fileURLToPath(import.meta.url)), '..', '..');
const STANDARD = join(ROOT, 'src', 'core', 'styles', 'standard-styles');
const READ_ONLY_BACKGROUND = '--standartTextBackgroundReadOnly';

// A browser counts file inputs, checkboxes, radios and ranges as :read-only, and the read-only look must not take over theirs.
describe('the look of read-only inputs', () => {
  const style = document.createElement('style');
  const added: Element[] = [];

  beforeAll(() => {
    style.textContent = compile(join(ROOT, 'src', 'core', 'styles', 'kc-global.scss'), {
      loadPaths: [STANDARD, join(ROOT, 'node_modules', 'bootstrap', 'scss')],
      quietDeps: true,
      silenceDeprecations: ['import', 'global-builtin', 'color-functions'],
    }).css;
    document.head.appendChild(style);
  });

  afterAll(() => style.remove());
  afterEach(() => added.splice(0).forEach((element) => element.remove()));

  const background = (markup: string): string => {
    const holder = document.createElement('div');
    holder.innerHTML = markup;
    document.body.appendChild(holder);
    added.push(holder);
    return cascadedValue(holder.querySelector('input') as HTMLInputElement, style.sheet as CSSStyleSheet, 'background-color');
  };

  it('weighs selectors as a browser does', () => {
    expect(specificityOf('input:read-only:where(:not([type="file"]))')).toEqual([0, 1, 1]);
    expect(specificityOf('input.form-control:read-only:not([type="file"])')).toEqual([0, 3, 1]);
    expect(specificityOf('.form-check-input:checked')).toEqual([0, 2, 0]);
  });

  it.each([
    ['switch', '<div class="form-check form-switch"><input class="form-check-input" type="checkbox" role="switch" checked></div>'],
    ['checkbox', '<input class="form-check-input" type="checkbox" checked>'],
    ['radio', '<input class="form-check-input" type="radio" checked>'],
    ['range', '<input class="form-range" type="range">'],
    ['file input', '<input class="form-control" type="file">'],
  ])('leaves the %s as it is', (_, markup) => {
    expect(background(markup)).not.toContain(READ_ONLY_BACKGROUND);
  });

  it('still marks a read-only text field', () => {
    expect(background('<input class="form-control" type="text" readonly>')).toContain(READ_ONLY_BACKGROUND);
  });
});
