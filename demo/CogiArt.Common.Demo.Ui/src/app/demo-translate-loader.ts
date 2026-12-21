// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Loads the demo's own language file (src/i18n/<lang>.json, a chunk per language); kcTranslateLoader merges it over the library
 * texts. English for a language without a file.
 * @param lang - The UI language whose file is wanted
 */
import { TranslateLoader } from '@ngx-translate/core';
import { from, Observable } from 'rxjs';
import { TranslationCatalogue, UiLanguage, UI_LANGUAGES } from '@cogiart/common/core';

const DEMO_FALLBACK_LANGUAGE: UiLanguage = 'en';

const DEMO_TRANSLATIONS: Readonly<Record<UiLanguage, () => Promise<{ default: TranslationCatalogue }>>> = {
  de: () => import('../i18n/de.json'),
  en: () => import('../i18n/en.json'),
  fr: () => import('../i18n/fr.json'),
  it: () => import('../i18n/it.json'),
};

export class DemoTranslateLoader implements TranslateLoader {
  getTranslation(lang: string): Observable<TranslationCatalogue> {
    const language = UI_LANGUAGES.find((code) => code === lang) ?? DEMO_FALLBACK_LANGUAGE;
    return from(DEMO_TRANSLATIONS[language]().then((module) => module.default));
  }
}