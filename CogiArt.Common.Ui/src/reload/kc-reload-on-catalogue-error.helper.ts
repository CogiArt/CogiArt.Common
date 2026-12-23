// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * For kcTranslateLoader in an app's TranslateLoader factory: kcTranslateLoader(loader, undefined, kcReloadOnCatalogueError()).
 * When the library's texts cannot be loaded (mostly after an update) the page is brought up to date like after a failed navigation,
 * and the texts of the message itself are handed back, as they are part of the first bundle.
 */
import { inject, Injector } from '@angular/core';
import { KcCatalogueFailureHandler, TranslationCatalogue, UiLanguage } from '../core';
import german from './i18n/de.json';
import english from './i18n/en.json';
import french from './i18n/fr.json';
import italian from './i18n/it.json';
import { kcIsChunkLoadError } from './kc-is-chunk-load-error.helper';
import { KcReloadAfterUpdateService } from './kc-reload-after-update.service';

const NOTICE_TEXTS: Readonly<Record<UiLanguage, TranslationCatalogue>> = { de: german, en: english, fr: french, it: italian };

export function kcReloadOnCatalogueError(): KcCatalogueFailureHandler {
  const injector = inject(Injector);
  return (error, language) => {
    if (!kcIsChunkLoadError(error)) return null;
    queueMicrotask(() => injector.get(KcReloadAfterUpdateService).openCurrent());
    return NOTICE_TEXTS[language];
  };
}
