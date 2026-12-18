// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The required app keys of the MCP area and the decision behind each. Rule: a text becomes a required app key when it says what an
 * external AI tool can do with the app's data and who receives that data (intro) or what the owner is responsible for when connecting a
 * tool (privacy); every other text names the app only through {{appName}} and stays a library text.
 */
import { missingRequiredAppKeys } from '../core';
import { TEST_APP_CATALOGUES } from '../testing/kc-translation.testing';
import { MCP_REQUIRED_APP_KEYS } from './required-app-keys.constants';
import mcpDe from './i18n/de.json';
import mcpEn from './i18n/en.json';
import mcpFr from './i18n/fr.json';
import mcpIt from './i18n/it.json';

const PRODUCT_NAMES: readonly string[] = ['distill', 'pennino', 'dodi', 'klacksy'];

describe('MCP_REQUIRED_APP_KEYS', () => {
  it('lists the two texts every app words itself', () => {
    expect(missingRequiredAppKeys({}, MCP_REQUIRED_APP_KEYS)).toEqual(['mcp-settings.intro', 'mcp-settings.privacy']);
  });

  it.each(Object.keys(TEST_APP_CATALOGUES))('lists nothing for a file that brings every text (%s)', (language) => {
    expect(missingRequiredAppKeys(TEST_APP_CATALOGUES[language], MCP_REQUIRED_APP_KEYS)).toEqual([]);
  });

  it.each([
    ['de', mcpDe],
    ['en', mcpEn],
    ['fr', mcpFr],
    ['it', mcpIt],
  ] as const)('the library catalogues hold no required app key and no product name (%s)', (_language, catalogue) => {
    const texts = catalogue as Readonly<Record<string, string>>;
    expect(MCP_REQUIRED_APP_KEYS.filter((key) => key in texts)).toEqual([]);
    expect(Object.entries(texts).filter(([, text]) => PRODUCT_NAMES.some((name) => text.toLowerCase().includes(name)))).toEqual([]);
  });
});
