// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Fixed values of the frame page: the query parameters that select it, its themes and roles, and per role neutral sample pages,
 * filter choices and texts, plus the footer links and the sample cards of the content area.
 */
import { KcBarRole, KcBarRoleName } from '@cogiart/common/bar';
import {
  KC_FRAME_FIXED_PAGE,
  KcFrameLink,
  KcIconBookOpenComponent,
  KcIconChatComponent,
  KcIconNotesComponent,
  KcIconRefreshComponent,
  KcIconTrayComponent,
} from '@cogiart/common/frame';
import { ThemeMode } from '@cogiart/common/theme';
import { FramePageNote } from './frame-page-note.interface';
import { FramePageSample } from './frame-page-sample.interface';

export const FRAME_PAGE_PAGE_PARAM = 'page';
export const FRAME_PAGE = 'frame';
export const FRAME_PAGE_THEME_PARAM = 'theme';
export const FRAME_PAGE_ROLE_PARAM = 'role';
export const FRAME_PAGE_THEMES: readonly ThemeMode[] = ['light', 'dark', 'warm'];
export const FRAME_PAGE_DEFAULT_THEME: ThemeMode = 'light';
export const FRAME_PAGE_DEFAULT_ROLE: KcBarRoleName = KcBarRole.LISTEN;
export const FRAME_PAGE_NOTIFICATION_COUNT = 2;
export const FRAME_PAGE_PARTS_PARAM = 'parts';
export const FRAME_PAGE_PARTS_ON = 'on';
export const FRAME_PAGE_PANEL_PARAM = 'panel';
export const FRAME_PAGE_PANEL_OPEN = 'open';
export const FRAME_PAGE_PROBLEM_PARAM = 'problem';
export const FRAME_PAGE_PROBLEM_ON = 'on';
export const FRAME_PAGE_CONCEALED_PARAM = 'concealed';
export const FRAME_PAGE_CONCEALED_ON = 'on';
export const FRAME_PAGE_PICTURE =
  'data:image/svg+xml,%3Csvg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 40 40"%3E%3Crect width="40" height="40" fill="slategray"/%3E%3Ccircle cx="20" cy="16" r="8" fill="white"/%3E%3C/svg%3E';
export const FRAME_PAGE_PANEL_LINES: readonly string[] = ['2 notes are due today', '1 account needs a new sign-in'];

export const FRAME_PAGE_LINKS: readonly KcFrameLink[] = [
  { id: 'imprint', label: 'Legal notice', path: '/imprint' },
  { id: 'privacy', label: 'Privacy', path: '/privacy' },
  { id: 'source', label: 'Source code', href: 'https://example.org/source' },
];

export const FRAME_PAGE_NOTES: readonly FramePageNote[] = [
  {
    title: 'Sample offer for painting work',
    meta: 'Business · today, 09:12',
    badges: ['Importance 5', 'Request', 'Due Friday'],
    text: 'The sender has sent an offer and keeps the price until Friday.',
    todo: 'Accept or decline by Friday.',
  },
  {
    title: 'Sample appointment moved',
    meta: 'Private · today, 08:40',
    badges: ['Importance 4', 'Appointment'],
    text: 'The practice suggests Tuesday at 2 pm.',
    todo: 'Confirm the appointment.',
  },
  {
    title: 'Sample invoice with a rather long title that has to wrap on a narrow screen',
    meta: 'Private · yesterday, 17:05',
    badges: ['Importance 3', 'Invoice'],
    text: 'The amount is unchanged and due at the end of the month.',
    todo: 'Pay the invoice.',
  },
];

export const FRAME_PAGE_PAGE_TITLES: Readonly<Record<string, string>> = {
  [KC_FRAME_FIXED_PAGE.SETTINGS.path]: 'Settings',
  [KC_FRAME_FIXED_PAGE.PROFILE.path]: 'My profile',
};

export const FRAME_PAGE_SECTIONS = { SHARED: 'demo-section-shared', OWN: 'demo-section-own' } as const;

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
  [KcBarRole.RESEARCH]: {
    logoLabel: 'Researching sample',
    searchPlaceholder: 'Search reports',
    pages: [{ ...NOTES_PAGE, label: 'Reports' }, DONE_PAGE],
    filterOptions: [{ value: '', label: 'All: Reports' }],
  },
};
