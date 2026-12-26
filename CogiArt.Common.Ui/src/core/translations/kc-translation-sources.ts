// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The library's text catalogues per UI language, one loader per area, loaded on demand so each language is a chunk of its own.
 */
import { UiLanguage } from '../ui-language.type';
import { TranslationCatalogue } from './translation-catalogue.type';

type CatalogueSource = () => Promise<TranslationCatalogue>;

const area = (load: () => Promise<{ default: TranslationCatalogue }>): CatalogueSource => () => load().then((module) => module.default);

export const KC_TRANSLATION_SOURCES: Readonly<Record<UiLanguage, readonly CatalogueSource[]>> = {
  de: [
    area(() => import('../i18n/de.json')),
    area(() => import('../../theme/i18n/de.json')),
    area(() => import('../../appearance/i18n/de.json')),
    area(() => import('../../speech/i18n/de.json')),
    area(() => import('../../llm/i18n/de.json')),
    area(() => import('../../mcp/i18n/de.json')),
    area(() => import('../../auth/i18n/de.json')),
    area(() => import('../../devices/i18n/de.json')),
    area(() => import('../../mcp-client/i18n/de.json')),
    area(() => import('../../bar/i18n/de.json')),
    area(() => import('../../frame/i18n/de.json')),
    area(() => import('../../app-link/i18n/de.json')),
    area(() => import('../../reload/i18n/de.json')),
    area(() => import('../../confirm/i18n/de.json')),
  ],
  en: [
    area(() => import('../i18n/en.json')),
    area(() => import('../../theme/i18n/en.json')),
    area(() => import('../../appearance/i18n/en.json')),
    area(() => import('../../speech/i18n/en.json')),
    area(() => import('../../llm/i18n/en.json')),
    area(() => import('../../mcp/i18n/en.json')),
    area(() => import('../../auth/i18n/en.json')),
    area(() => import('../../devices/i18n/en.json')),
    area(() => import('../../mcp-client/i18n/en.json')),
    area(() => import('../../bar/i18n/en.json')),
    area(() => import('../../frame/i18n/en.json')),
    area(() => import('../../app-link/i18n/en.json')),
    area(() => import('../../reload/i18n/en.json')),
    area(() => import('../../confirm/i18n/en.json')),
  ],
  fr: [
    area(() => import('../i18n/fr.json')),
    area(() => import('../../theme/i18n/fr.json')),
    area(() => import('../../appearance/i18n/fr.json')),
    area(() => import('../../speech/i18n/fr.json')),
    area(() => import('../../llm/i18n/fr.json')),
    area(() => import('../../mcp/i18n/fr.json')),
    area(() => import('../../auth/i18n/fr.json')),
    area(() => import('../../devices/i18n/fr.json')),
    area(() => import('../../mcp-client/i18n/fr.json')),
    area(() => import('../../bar/i18n/fr.json')),
    area(() => import('../../frame/i18n/fr.json')),
    area(() => import('../../app-link/i18n/fr.json')),
    area(() => import('../../reload/i18n/fr.json')),
    area(() => import('../../confirm/i18n/fr.json')),
  ],
  it: [
    area(() => import('../i18n/it.json')),
    area(() => import('../../theme/i18n/it.json')),
    area(() => import('../../appearance/i18n/it.json')),
    area(() => import('../../speech/i18n/it.json')),
    area(() => import('../../llm/i18n/it.json')),
    area(() => import('../../mcp/i18n/it.json')),
    area(() => import('../../auth/i18n/it.json')),
    area(() => import('../../devices/i18n/it.json')),
    area(() => import('../../mcp-client/i18n/it.json')),
    area(() => import('../../bar/i18n/it.json')),
    area(() => import('../../frame/i18n/it.json')),
    area(() => import('../../app-link/i18n/it.json')),
    area(() => import('../../reload/i18n/it.json')),
    area(() => import('../../confirm/i18n/it.json')),
  ],
};
