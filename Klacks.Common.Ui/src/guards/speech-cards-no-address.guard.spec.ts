// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { readFileSync } from 'fs';
import { basename, dirname, resolve } from 'path';
import { fileURLToPath } from 'url';
import { collectFiles } from '../testing/source-files.testing';

const SPEECH_AREA = resolve(dirname(fileURLToPath(import.meta.url)), '..', 'speech');
const TEMPLATE_EXTENSION = '.component.html';
const FORBIDDEN: readonly (readonly [string, RegExp])[] = [
  ['an address field', /type\s*=\s*["']url["']/i],
  ['a password or key field', /type\s*=\s*["']password["']|<[a-z]+-password-input\b/i],
  ['an address or key id', /id\s*=\s*["'][^"']*(?:address|url|key)[^"']*["']/i],
  ['a form with a save button', /<form\b|type\s*=\s*["']submit["']/i],
];
const RULE =
  'The speech cards never ask for the address of Klacks.Stt or a key: the app knows the address itself (its configuration hands ' +
  'it to the API) and every change saves itself, so there is no form and no save button.';

describe('the speech cards ask for no address and no key', () => {
  const templates = collectFiles(SPEECH_AREA, (path) => path.endsWith(TEMPLATE_EXTENSION));

  it('scans the speech cards', () => {
    expect(templates.map((path) => basename(path))).toEqual(
      expect.arrayContaining([
        'speech-settings-card.component.html',
        'speech-glossary-card.component.html',
        'speech-microphone-test-card.component.html',
        'speech-voice-card.component.html',
      ]),
    );
  });

  it.each(FORBIDDEN)('no template has %s', (_name, pattern) => {
    const offenders = templates.filter((path) => pattern.test(readFileSync(path, 'utf8'))).map((path) => basename(path));

    expect({ offenders, rule: RULE }).toEqual({ offenders: [], rule: RULE });
  });
});
