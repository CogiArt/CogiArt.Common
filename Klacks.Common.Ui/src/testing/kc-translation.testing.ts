// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Translations for specs: the library's language files merged like kcTranslateLoader does, plus a stand-in app catalogue with
 * the texts every app must bring, returned at once (no import, no HTTP) so a spec can switch the language and read texts
 * synchronously. English for a language without a file.
 */
import { importProvidersFrom } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { TranslateLoader, TranslateModule, TranslateService } from '@ngx-translate/core';
import { Observable, of } from 'rxjs';
import appearanceDe from '../appearance/i18n/de.json';
import appearanceEn from '../appearance/i18n/en.json';
import appearanceFr from '../appearance/i18n/fr.json';
import appearanceIt from '../appearance/i18n/it.json';
import { mergeCatalogues, TranslationCatalogue } from '../core';
import themeDe from '../theme/i18n/de.json';
import themeEn from '../theme/i18n/en.json';
import themeFr from '../theme/i18n/fr.json';
import themeIt from '../theme/i18n/it.json';

export const TEST_APP_NAME = 'TestApp';

export const TEST_APP_CATALOGUES: Readonly<Record<string, TranslationCatalogue>> = {
  de: { 'profile.settings.language-hint': 'Hinweis der App zur Sprache.' },
  en: { 'profile.settings.language-hint': 'The app hint about the language.' },
  fr: { 'profile.settings.language-hint': "L'indication de l'app sur la langue." },
  it: { 'profile.settings.language-hint': "L'indicazione dell'app sulla lingua." },
};

const LIBRARY: Readonly<Record<string, readonly TranslationCatalogue[]>> = {
  de: [themeDe, appearanceDe],
  en: [themeEn, appearanceEn],
  fr: [themeFr, appearanceFr],
  it: [themeIt, appearanceIt],
};

export class KcBundledTranslateLoader implements TranslateLoader {
  getTranslation(lang: string): Observable<TranslationCatalogue> {
    const language = lang in LIBRARY ? lang : 'en';
    return of(mergeCatalogues(LIBRARY[language], TEST_APP_CATALOGUES[language], TEST_APP_NAME));
  }
}

export const kcTestTranslation = () =>
  importProvidersFrom(TranslateModule.forRoot({ loader: { provide: TranslateLoader, useClass: KcBundledTranslateLoader } }));

export const useEnglish = (): void => {
  TestBed.inject(TranslateService).use('en');
};
