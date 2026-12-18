// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The required app keys of the McpClient area: what the app does with the other apps' tools and where their data goes are the app's
 * words; the optional connection hint too. The library catalogues hold none of them and no product name.
 */
import { missingRequiredAppKeys } from '../core';
import { TEST_APP_CATALOGUES } from '../testing/kc-translation.testing';
import { MCP_CLIENT_OPTIONAL_APP_KEYS, MCP_CLIENT_REQUIRED_APP_KEYS } from './required-app-keys.constants';
import mcpClientDe from './i18n/de.json';
import mcpClientEn from './i18n/en.json';
import mcpClientFr from './i18n/fr.json';
import mcpClientIt from './i18n/it.json';

const PRODUCT_NAMES: readonly string[] = ['regista', 'distill', 'pennino', 'dodi', 'klacksy'];

describe('MCP_CLIENT_REQUIRED_APP_KEYS', () => {
  it('lists the two texts every app words itself', () => {
    expect(missingRequiredAppKeys({}, MCP_CLIENT_REQUIRED_APP_KEYS)).toEqual(['mcp-client.app.data-flow', 'mcp-client.app.intro']);
  });

  it.each(Object.keys(TEST_APP_CATALOGUES))('lists nothing for a file that brings every text (%s)', (language) => {
    expect(missingRequiredAppKeys(TEST_APP_CATALOGUES[language], MCP_CLIENT_REQUIRED_APP_KEYS)).toEqual([]);
  });

  it.each([
    ['de', mcpClientDe],
    ['en', mcpClientEn],
    ['fr', mcpClientFr],
    ['it', mcpClientIt],
  ] as const)('the library catalogues hold no app key and no product name (%s)', (_language, catalogue) => {
    const texts = catalogue as Readonly<Record<string, string>>;
    expect([...MCP_CLIENT_REQUIRED_APP_KEYS, ...MCP_CLIENT_OPTIONAL_APP_KEYS].filter((key) => key in texts)).toEqual([]);
    expect(Object.entries(texts).filter(([, text]) => PRODUCT_NAMES.some((name) => text.toLowerCase().includes(name)))).toEqual([]);
  });
});
