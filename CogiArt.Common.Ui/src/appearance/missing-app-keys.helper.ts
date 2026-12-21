// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Lists the texts the appearance card needs from the app that one app language file lacks or leaves empty, so an app spec can
 * fail with their names instead of the page showing raw keys.
 * @param appTranslations - One language file of the app
 */
import { missingRequiredAppKeys, TranslationCatalogue } from '../core';
import { APPEARANCE_REQUIRED_APP_KEYS } from './required-app-keys.constants';

export function missingAppKeys(appTranslations: TranslationCatalogue): string[] {
  return missingRequiredAppKeys(appTranslations, APPEARANCE_REQUIRED_APP_KEYS);
}
