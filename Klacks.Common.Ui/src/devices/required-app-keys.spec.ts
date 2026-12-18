// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The required app keys of the Devices area: the name of the app's own client and what a paired device can do with the app's data are
 * the app's words; every other text names the app only through {{appName}} and the client through {{client}}.
 */
import { missingRequiredAppKeys } from '../core';
import { TEST_APP_CATALOGUES } from '../testing/kc-translation.testing';
import { DEVICES_REQUIRED_APP_KEYS } from './required-app-keys.constants';
import devicesDe from './i18n/de.json';
import devicesEn from './i18n/en.json';
import devicesFr from './i18n/fr.json';
import devicesIt from './i18n/it.json';

const PRODUCT_NAMES: readonly string[] = ['distill', 'pennino', 'dodi', 'klacksy'];

describe('DEVICES_REQUIRED_APP_KEYS', () => {
  it('lists the two texts every app words itself', () => {
    expect(missingRequiredAppKeys({}, DEVICES_REQUIRED_APP_KEYS)).toEqual(['devices.app.client-name', 'devices.app.scope-explanation']);
  });

  it.each(Object.keys(TEST_APP_CATALOGUES))('lists nothing for a file that brings every text (%s)', (language) => {
    expect(missingRequiredAppKeys(TEST_APP_CATALOGUES[language], DEVICES_REQUIRED_APP_KEYS)).toEqual([]);
  });

  it.each([
    ['de', devicesDe],
    ['en', devicesEn],
    ['fr', devicesFr],
    ['it', devicesIt],
  ] as const)('the library catalogues hold no required app key and no product name (%s)', (_language, catalogue) => {
    const texts = catalogue as Readonly<Record<string, string>>;
    expect(DEVICES_REQUIRED_APP_KEYS.filter((key) => key in texts)).toEqual([]);
    expect(Object.entries(texts).filter(([, text]) => PRODUCT_NAMES.some((name) => text.toLowerCase().includes(name)))).toEqual([]);
  });
});
