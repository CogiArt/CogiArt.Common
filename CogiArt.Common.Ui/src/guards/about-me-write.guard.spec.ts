// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Guard: only the card of the details writes them. No other code of the library knows the route or uses the service that does.
 */
import { readFileSync } from 'fs';
import { basename, dirname, resolve } from 'path';
import { fileURLToPath } from 'url';
import { collectFiles } from '../testing/source-files.testing';

const SOURCE = resolve(dirname(fileURLToPath(import.meta.url)), '..');

describe('the details of the owner are written by their card only', () => {
  const files = collectFiles(SOURCE, (path) => /(?<!\.spec)\.ts$/.test(path));
  const naming = (text: string): string[] => files.filter((path) => readFileSync(path, 'utf8').includes(text)).map((path) => basename(path)).sort();

  it('keeps the route in the one service', () => {
    expect(naming("'/about-me'")).toEqual(['data-about-me.service.ts']);
  });

  it('has the card as the only user of the service', () => {
    expect(naming('DataAboutMeService')).toEqual(['data-about-me.service.ts', 'kc-about-me-card.component.ts']);
  });
});
