// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { UiLanguage } from '../ui-language.type';
import { TranslationCatalogue } from './translation-catalogue.type';

/** Told that the library's texts could not be loaded; returns texts to use instead, or null to fail. */
export type KcCatalogueFailureHandler = (error: unknown, language: UiLanguage) => TranslationCatalogue | null;
