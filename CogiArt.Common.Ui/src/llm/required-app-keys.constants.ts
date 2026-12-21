// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Texts the LLM settings show but every app words itself, because they say what the app does with the answers of a model (which
 * texts go to the provider, what the app writes), how the app starts, which channels it reads, or its token budget; each app's
 * language files must contain them (check with missingRequiredAppKeys).
 */
export const LLM_REQUIRED_APP_KEYS: readonly string[] = [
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
];
