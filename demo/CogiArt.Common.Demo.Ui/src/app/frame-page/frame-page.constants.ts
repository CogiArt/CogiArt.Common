// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Fixed values of the frame page: the query parameters that select it, its themes and roles, and per role neutral sample pages,
 * filter choices and texts, plus the footer links and the sample cards of the content area.
 */
import { KcBarRole, KcBarRoleName } from '@cogiart/common/bar';
import {
  KcFrameLink,
  KcIconBookOpenComponent,
  KcIconChatComponent,
  KcIconNotesComponent,
  KcIconRefreshComponent,
  KcIconTrayComponent,
} from '@cogiart/common/frame';
import { ThemeMode } from '@cogiart/common/theme';
import { FramePageSample } from './frame-page-sample.interface';

export const FRAME_PAGE_PAGE_PARAM = 'page';
export const FRAME_PAGE = 'frame';
export const FRAME_PAGE_THEME_PARAM = 'theme';
export const FRAME_PAGE_ROLE_PARAM = 'role';
export const FRAME_PAGE_THEMES: readonly ThemeMode[] = ['light', 'dark'];
export const FRAME_PAGE_DEFAULT_THEME: ThemeMode = 'light';
export const FRAME_PAGE_DEFAULT_ROLE: KcBarRoleName = KcBarRole.LISTEN;
export const FRAME_PAGE_NOTIFICATION_COUNT = 2;

export const FRAME_PAGE_LINKS: readonly KcFrameLink[] = [
  { id: 'imprint', label: 'Legal notice', path: '/imprint' },
  { id: 'privacy', label: 'Privacy', path: '/privacy' },
  { id: 'source', label: 'Source code', href: 'https://example.org/source' },
];

export const FRAME_PAGE_CARDS: readonly { readonly title: string; readonly text: string }[] = [
  { title: 'Sample card one', text: 'Dummy text that stands for the content of the app. The frame shows whatever the app puts here.' },
  { title: 'Sample card two', text: 'A second block of dummy text, so the content area has something to lay out next to the rail.' },
  { title: 'Sample card three', text: 'A third block of dummy text.' },
];

const NOTES_PAGE = { id: 'notes', path: '/notes', label: 'Notes', icon: KcIconNotesComponent };
const DONE_PAGE = { id: 'done', path: '/done', label: 'Put away', icon: KcIconTrayComponent };

export const FRAME_PAGE_SAMPLES: Readonly<Record<KcBarRoleName, FramePageSample>> = {
  [KcBarRole.LISTEN]: {
    logoLabel: 'Listening sample',
    searchPlaceholder: 'Search notes',
    pages: [NOTES_PAGE, DONE_PAGE, { id: 'fetch', path: '/fetch', label: 'Fetch', icon: KcIconRefreshComponent }],
    filterOptions: [
      { value: '', label: 'All: Notes' },
      { value: 'urgent', label: 'Importance 5' },
    ],
  },
  [KcBarRole.WRITE]: {
    logoLabel: 'Writing sample',
    searchPlaceholder: 'Search drafts',
    pages: [{ ...NOTES_PAGE, label: 'Drafts' }, DONE_PAGE],
    filterOptions: [{ value: '', label: 'All: Drafts' }],
  },
  [KcBarRole.CONDUCT]: {
    logoLabel: 'Conducting sample',
    searchPlaceholder: 'Search conversations',
    pages: [
      { id: 'notes', path: '/notes', label: 'Conversations', icon: KcIconChatComponent },
      { id: 'memory', path: '/memory', label: 'Memory', icon: KcIconBookOpenComponent },
    ],
    filterOptions: [{ value: '', label: 'All: Conversations' }],
  },
};
