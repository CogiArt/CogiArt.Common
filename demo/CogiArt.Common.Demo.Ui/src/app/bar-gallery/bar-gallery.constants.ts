// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Fixed values of the bar gallery page: the query parameters that select it, its themes, the hint flag value, the three bars with their role and dummy text, and the id of the page.
 */
import { KcBarRole } from '@cogiart/common/bar';
import { ThemeMode } from '@cogiart/common/theme';
import { BarGalleryEntry } from './bar-gallery-entry.interface';

export const BAR_GALLERY_PAGE_PARAM = 'page';
export const BAR_GALLERY_PAGE = 'bar-gallery';
export const BAR_GALLERY_THEME_PARAM = 'theme';
export const BAR_GALLERY_HINT_PARAM = 'hint';
export const BAR_GALLERY_HINT_ON = '1';
export const BAR_GALLERY_THEMES: readonly ThemeMode[] = ['light', 'dark'];
export const BAR_GALLERY_DEFAULT_THEME: ThemeMode = 'light';
export const BAR_GALLERY_PAGE_ID = 'demo-bar-gallery';


export const BAR_GALLERY_ENTRIES: readonly BarGalleryEntry[] = [
  { role: KcBarRole.LISTEN, roleName: 'Listen', text: 'Dummy text for the listening bar' },
  { role: KcBarRole.WRITE, roleName: 'Write', text: 'Dummy text for the writing bar' },
  { role: KcBarRole.CONDUCT, roleName: 'Conduct', text: 'Dummy text for the conducting bar' },
];
export const BAR_GALLERY_IDLE_PHASE = 'idle';
