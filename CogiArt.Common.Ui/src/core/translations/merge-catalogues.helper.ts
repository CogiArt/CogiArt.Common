// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Merges the library's text catalogues of one language with the app's catalogue: library parts first, the app last, so an app
 * key overrides a library key of the same name. The placeholder {{appName}} in a library text is replaced by the app's name.
 * @param libraryParts - The library's catalogues of the language, one per area
 * @param app - The app's catalogue of the language
 * @param appName - The name of the including app
 */
import { TranslationCatalogue } from './translation-catalogue.type';

const APP_NAME_PLACEHOLDER = /\{\{\s*appName\s*\}\}/g;

export function mergeCatalogues(
  libraryParts: readonly TranslationCatalogue[],
  app: TranslationCatalogue,
  appName: string,
): TranslationCatalogue {
  const library = Object.fromEntries(
    libraryParts.flatMap((part) => Object.entries(part)).map(([key, text]) => [key, text.replace(APP_NAME_PLACEHOLDER, appName)]),
  );
  return { ...library, ...app };
}
