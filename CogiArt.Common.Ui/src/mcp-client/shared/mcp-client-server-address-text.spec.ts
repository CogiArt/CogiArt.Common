// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { readdirSync, readFileSync } from 'fs';
import { dirname, join, resolve } from 'path';
import { fileURLToPath } from 'url';
import { McpClientErrorKeys } from './mcp-client-error-keys.constants';

const I18N = resolve(dirname(fileURLToPath(import.meta.url)), '..', 'i18n');
const APP_NAME = '{{appName}}';

describe('the text for an address a server refuses', () => {
  // On a server the app's own address is refused too, also one that starts with https and leads to an allowed host.
  it.each(readdirSync(I18N))('names the app twice in %s: for the allowed hosts and for its own address', (file) => {
    const catalogue = JSON.parse(readFileSync(join(I18N, file), 'utf8')) as Record<string, string>;

    expect(catalogue[McpClientErrorKeys.BASE_URL_SERVER].split(APP_NAME).length - 1).toBe(2);
  });
});
