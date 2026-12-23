// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Fixed values of the bar gallery page: the query parameters that select it, its themes, the hint and narrow and panel flag values (with the panel each bar gets a conversation panel with a bubble of the owner and more lines than fit), the three bars with their role, dummy text and shape (one multiline, one with a switchable role icon), and the id of the page.
 */
import { KcBarRole } from '@cogiart/common/bar';
import { ThemeMode } from '@cogiart/common/theme';
import { BarGalleryEntry } from './bar-gallery-entry.interface';

export const BAR_GALLERY_PAGE_PARAM = 'page';
export const BAR_GALLERY_PAGE = 'bar-gallery';
export const BAR_GALLERY_THEME_PARAM = 'theme';
export const BAR_GALLERY_HINT_PARAM = 'hint';
export const BAR_GALLERY_HINT_ON = '1';
export const BAR_GALLERY_NARROW_PARAM = 'narrow';
export const BAR_GALLERY_NARROW_ON = '1';
export const BAR_GALLERY_PANEL_PARAM = 'panel';
export const BAR_GALLERY_PANEL_ON = '1';
export const BAR_GALLERY_PANEL_QUESTION = 'Dummy text of the owner';
export const BAR_GALLERY_PANEL_ANSWERS: readonly number[] = [1, 2, 3, 4, 5, 6];
export const BAR_GALLERY_THEMES: readonly ThemeMode[] = ['light', 'dark'];
export const BAR_GALLERY_DEFAULT_THEME: ThemeMode = 'light';
export const BAR_GALLERY_PAGE_ID = 'demo-bar-gallery';


export const BAR_GALLERY_ENTRIES: readonly BarGalleryEntry[] = [
  { role: KcBarRole.LISTEN, roleName: 'Listen', text: 'Dummy text for the listening bar', multiline: false, switchable: false },
  { role: KcBarRole.WRITE, roleName: 'Write', text: 'Dummy text for the writing bar', multiline: false, switchable: true },
  {
    role: KcBarRole.CONDUCT,
    roleName: 'Conduct',
    text: 'Dummy text for the conducting bar.\nA second line, and a third one,\nso the field and the bar have grown.',
    multiline: true,
    switchable: false,
  },
];
export const BAR_GALLERY_IDLE_PHASE = 'idle';
