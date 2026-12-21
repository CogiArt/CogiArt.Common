// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Lists the texts of one area's required app keys that one app language file lacks or leaves empty, so an app spec can fail with
 * their names instead of the page showing raw keys.
 * @param appTranslations - One language file of the app
 * @param requiredKeys - The keys the area needs from the app, e.g. SPEECH_REQUIRED_APP_KEYS
 */
import { TranslationCatalogue } from './translations/translation-catalogue.type';

export function missingRequiredAppKeys(appTranslations: TranslationCatalogue, requiredKeys: readonly string[]): string[] {
  return requiredKeys.filter((key) => !appTranslations[key]?.trim());
}
