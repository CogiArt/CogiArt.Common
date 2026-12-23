// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Reads the query string of the demo page address into the settings of the bar gallery page.
 * @param search - The query string of the address, with or without the leading question mark
 */
import {
  BAR_GALLERY_DEFAULT_THEME,
  BAR_GALLERY_HINT_ON,
  BAR_GALLERY_HINT_PARAM,
  BAR_GALLERY_NARROW_ON,
  BAR_GALLERY_NARROW_PARAM,
  BAR_GALLERY_PAGE,
  BAR_GALLERY_PAGE_PARAM,
  BAR_GALLERY_PANEL_ON,
  BAR_GALLERY_PANEL_PARAM,
  BAR_GALLERY_THEME_PARAM,
  BAR_GALLERY_THEMES,
} from './bar-gallery.constants';
import { BarGalleryParams } from './bar-gallery-params.interface';

export function parseBarGalleryParams(search: string): BarGalleryParams {
  const query = new URLSearchParams(search);
  const requested = BAR_GALLERY_THEMES.find((theme) => theme === query.get(BAR_GALLERY_THEME_PARAM));
  return {
    active: query.get(BAR_GALLERY_PAGE_PARAM) === BAR_GALLERY_PAGE,
    theme: requested ?? BAR_GALLERY_DEFAULT_THEME,
    hint: query.get(BAR_GALLERY_HINT_PARAM) === BAR_GALLERY_HINT_ON,
    narrow: query.get(BAR_GALLERY_NARROW_PARAM) === BAR_GALLERY_NARROW_ON,
    panel: query.get(BAR_GALLERY_PANEL_PARAM) === BAR_GALLERY_PANEL_ON,
  };
}
