// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Reads the query string of the demo page address into the settings of the sections page.
 * @param search - The query string of the address, with or without the leading question mark
 */
import { SectionsPageParams } from './sections-page-params.interface';

const PAGE = 'sections';
const PAGE_PARAM = 'page';
const THEME_PARAM = 'theme';
const VARIANT_PARAM = 'variant';
const VIEW_PARAM = 'view';
const THEMES: readonly SectionsPageParams['theme'][] = ['light', 'dark', 'warm'];
const VARIANTS: readonly SectionsPageParams['variant'][] = ['rows', 'silent', 'plain'];
const VIEWS: readonly SectionsPageParams['view'][] = ['settings', 'profile'];

export function parseSectionsPageParams(search: string): SectionsPageParams {
  const query = new URLSearchParams(search);
  return {
    active: query.get(PAGE_PARAM) === PAGE,
    theme: THEMES.find((theme) => theme === query.get(THEME_PARAM)) ?? THEMES[0],
    variant: VARIANTS.find((variant) => variant === query.get(VARIANT_PARAM)) ?? VARIANTS[0],
    view: VIEWS.find((view) => view === query.get(VIEW_PARAM)) ?? VIEWS[0],
  };
}
