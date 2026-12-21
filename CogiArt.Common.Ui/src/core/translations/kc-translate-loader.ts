// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Translation loader of an including app: it loads the library's texts of the language (English for a language the library has
 * no texts for) and the app's own texts through the app's loader, and merges them with mergeCatalogues (the app wins).
 * kcTranslateLoader builds it inside the app's TranslateLoader factory and takes the app name from KC_APP_NAME.
 * @param appLoader - The app's own loader, e.g. one reading assets/i18n/<lang>.json
 * @param appName - The app's name for the {{appName}} placeholder
 */
import { inject } from '@angular/core';
import { TranslateLoader } from '@ngx-translate/core';
import { forkJoin, from, map, Observable } from 'rxjs';
import { KC_APP_NAME } from '../kc-tokens';
import { DEFAULT_LANGUAGE, UI_LANGUAGES } from '../ui-languages.constants';
import { KC_TRANSLATION_SOURCES } from './kc-translation-sources';
import { mergeCatalogues } from './merge-catalogues.helper';
import { TranslationCatalogue } from './translation-catalogue.type';

export class KcTranslateLoader implements TranslateLoader {
  constructor(
    private readonly appLoader: TranslateLoader,
    private readonly appName: string,
  ) {}

  getTranslation(lang: string): Observable<TranslationCatalogue> {
    const language = UI_LANGUAGES.find((code) => code === lang) ?? DEFAULT_LANGUAGE;
    const library = from(Promise.all(KC_TRANSLATION_SOURCES[language].map((load) => load())));
    const app = this.appLoader.getTranslation(lang) as Observable<TranslationCatalogue>;
    return forkJoin([library, app]).pipe(map(([parts, own]) => mergeCatalogues(parts, own, this.appName)));
  }
}

export function kcTranslateLoader(appLoader: TranslateLoader, appName: string = inject(KC_APP_NAME)): TranslateLoader {
  return new KcTranslateLoader(appLoader, appName);
}
