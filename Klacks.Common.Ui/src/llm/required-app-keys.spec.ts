// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The required app keys of the LLM area and the decision behind each. Rule: a text becomes a required app key when it says what the
 * app does with the answers of a model or which of its texts go to the provider (intro, intro-details(-title), provider.privacy(-title),
 * readiness.lead "cannot write notes", model.no-default), how the app starts or adds its providers (provider.empty "restart … adds the
 * standard providers", model.empty), or its token budget (model.sync-hint, sync.skipped.budget-exhausted,
 * provider.discover-search-skipped-budget); sync-log.hint is on the plan's list because it says how many rows the app keeps.
 * Every other text that named the product is a library text with {{appName}}: model.delete-message, model.error.id-invalid,
 * model.error.invalid, model.error.unknown-provider, model.field.id, model.field.id-hint, model.fields-explained, model.sync-running,
 * provider.address-change-warning, provider.delete-message, provider.discover-importing, provider.discover-intro,
 * provider.discover-intro-title, provider.discover-loading, provider.discover-result-skipped, provider.discover-search-not-configured,
 * provider.discover-searching, provider.enabled-hint-add, provider.error.add-invalid, provider.error.invalid, provider.key-hint,
 * provider.key-hint-add, provider.key-switches-on. readiness.short and readiness.link are used only by app pages and are not in the
 * library; the general, polling and briefing cards stay in the app.
 */
import { missingRequiredAppKeys } from '../core';
import { TEST_APP_CATALOGUES } from '../testing/kc-translation.testing';
import { LLM_REQUIRED_APP_KEYS } from './required-app-keys.constants';
import llmDe from './i18n/de.json';
import llmEn from './i18n/en.json';
import llmFr from './i18n/fr.json';
import llmIt from './i18n/it.json';

const PRODUCT_NAMES: readonly string[] = ['distill', 'pennino', 'dodi', 'klacksy'];

describe('LLM_REQUIRED_APP_KEYS', () => {
  it('lists the thirteen texts every app words itself', () => {
    expect(missingRequiredAppKeys({}, LLM_REQUIRED_APP_KEYS)).toEqual([
      'ai-settings.intro',
      'ai-settings.intro-details-title',
      'ai-settings.intro-details',
      'ai-settings.provider.privacy-title',
      'ai-settings.provider.privacy',
      'ai-settings.provider.empty',
      'ai-settings.model.empty',
      'ai-settings.model.no-default',
      'ai-settings.readiness.lead',
      'ai-settings.model.sync-hint',
      'ai-settings.sync-log.hint',
      'ai-settings.sync.skipped.budget-exhausted',
      'ai-settings.provider.discover-search-skipped-budget',
    ]);
  });

  it.each(Object.keys(TEST_APP_CATALOGUES))('lists nothing for a file that brings every text (%s)', (language) => {
    expect(missingRequiredAppKeys(TEST_APP_CATALOGUES[language], LLM_REQUIRED_APP_KEYS)).toEqual([]);
  });

  it.each([
    ['de', llmDe],
    ['en', llmEn],
    ['fr', llmFr],
    ['it', llmIt],
  ] as const)('the library catalogues hold no required app key and no product name (%s)', (_language, catalogue) => {
    const texts = catalogue as Readonly<Record<string, string>>;
    expect(LLM_REQUIRED_APP_KEYS.filter((key) => key in texts)).toEqual([]);
    expect(Object.entries(texts).filter(([, text]) => PRODUCT_NAMES.some((name) => text.toLowerCase().includes(name)))).toEqual([]);
  });
});
