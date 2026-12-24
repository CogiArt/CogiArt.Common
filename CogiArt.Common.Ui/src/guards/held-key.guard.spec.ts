// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Guard: every dialog of the library and every card that leads to a confirmation refuses held keys.
 */
import { existsSync, readFileSync } from 'fs';
import { dirname, resolve } from 'path';
import { fileURLToPath } from 'url';
import { collectFiles } from '../testing/source-files.testing';

const SOURCE = resolve(dirname(fileURLToPath(import.meta.url)), '..');
const REFUSAL = 'hostDirectives: [KcRefuseHeldKeyDirective]';
const DIALOG_OR_STEP_UP = /-dialog\.component\.ts$|kc-step-up-(form|again)\.component\.ts$/;
const CONFIRMS = /KcConfirmDialogComponent,|<kc-step-up-form|<kc-step-up-again/;

describe('held keys never confirm', () => {
  const components = collectFiles(SOURCE, (path) => path.endsWith('.component.ts'));

  it('covers every dialog, the step-up form and every card that asks for a confirmation', () => {
    const concerned = components.filter((path) => {
      const template = path.replace(/\.ts$/, '.html');
      const text = readFileSync(path, 'utf8') + (existsSync(template) ? readFileSync(template, 'utf8') : '');
      return DIALOG_OR_STEP_UP.test(path) || CONFIRMS.test(text);
    });

    expect(concerned.length).toBeGreaterThan(8);
    expect(concerned.filter((path) => !readFileSync(path, 'utf8').includes(REFUSAL))).toEqual([]);
  });
});
