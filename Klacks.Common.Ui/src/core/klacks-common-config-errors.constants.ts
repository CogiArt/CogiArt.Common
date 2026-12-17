// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The texts of a refused library configuration, thrown by provideKlacksCommon while the app's providers are built.
 */
import { UiLanguage } from './ui-language.type';

const LIST_SEPARATOR = ', ';

export const unsupportedFallbackLanguageError = (fallback: UiLanguage, supported: readonly UiLanguage[]): string =>
  `Klacks.Common: fallbackLanguage "${fallback}" is not one of the supported languages (${supported.join(LIST_SEPARATOR)}).`;
