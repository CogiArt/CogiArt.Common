// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Fixed values of the app link page: the query parameters that select it, its themes and states of the linked card, and fake
 * answers of the AppLink routes (neutral sample names, example.com addresses, no real code).
 */
import { ThemeMode } from '@cogiart/common/theme';

export const APP_LINK_PAGE = 'app-link';
export const APP_LINK_PAGE_PAGE_PARAM = 'page';
export const APP_LINK_PAGE_THEME_PARAM = 'theme';
export const APP_LINK_PAGE_STATE_PARAM = 'state';
export const APP_LINK_PAGE_CODE_PARAM = 'code';
export const APP_LINK_PAGE_ROLE_PARAM = 'role';
export const APP_LINK_PAGE_THEMES: readonly ThemeMode[] = ['light', 'dark'];
export const APP_LINK_PAGE_STATES = ['connect', 'preview', 'active', 'reconnect'] as const;
export const APP_LINK_PAGE_DEFAULT_THEME: ThemeMode = 'light';
export const APP_LINK_PAGE_DEFAULT_STATE = 'active';
export const APP_LINK_PAGE_CODE_ON = '1';
export const APP_LINK_PAGE_CREATE_SELECTOR = '#kc-app-link-create';

const SOURCE_NAME = 'Sample hub';
const SOURCE_ADDRESS = 'https://hub.example.com';
const CHECKED = '2026-12-22T09:30:00Z';

const NOTES = {
  providers: [
    { providerId: 'alpha', providerName: 'Alpha AI', kind: 0, baseUrl: 'https://alpha.example.com' },
    { providerId: 'beta', providerName: 'Beta AI', kind: 1, baseUrl: 'https://beta.example.com' },
    { providerId: 'gamma', providerName: 'Gamma AI', kind: 2, baseUrl: null },
    { providerId: 'delta', providerName: 'Delta AI', kind: 6, baseUrl: null },
  ],
  onlyAtSource: ['Local model server'],
  defaultNotUsable: null,
  skippedModels: [],
  switchedOffModels: [],
  addressChanges: [{ providerName: 'Alpha AI', oldAddress: 'https://old.example.com', newAddress: 'https://alpha.example.com', changedUtc: CHECKED }],
};

const LINKED = { sourceName: SOURCE_NAME, sourceAddress: SOURCE_ADDRESS, lastCheckUtc: CHECKED, lastSuccessUtc: CHECKED, problem: 0, notes: NOTES };

export const APP_LINK_PAGE_STATUS = {
  connect: { state: 0, sourceName: null, sourceAddress: null, lastCheckUtc: null, lastSuccessUtc: null, problem: 0, notes: null },
  preview: { ...LINKED, state: 1, notes: null },
  active: { ...LINKED, state: 2 },
  reconnect: { ...LINKED, state: 2, problem: 4 },
} as const;

export const APP_LINK_PAGE_PREVIEW = { contentTag: 'sample', sourceName: SOURCE_NAME, sourceAddress: SOURCE_ADDRESS, notes: NOTES };

export const APP_LINK_PAGE_CLIENTS = {
  locked: false,
  linked: false,
  clients: [
    { id: '1', label: '', state: 0, createdUtc: CHECKED, codeExpiresUtc: '2026-12-22T09:40:00Z', lastUsedUtc: null, revokedUtc: null },
    { id: '2', label: 'Writing app', state: 1, createdUtc: CHECKED, codeExpiresUtc: null, lastUsedUtc: CHECKED, revokedUtc: null },
    { id: '4', label: 'Writing app', state: 1, createdUtc: '2026-11-22T09:30:00Z', codeExpiresUtc: null, lastUsedUtc: null, revokedUtc: null },
    { id: '3', label: 'Old laptop', state: 2, createdUtc: CHECKED, codeExpiresUtc: null, lastUsedUtc: null, revokedUtc: CHECKED },
  ],
};

export const APP_LINK_PAGE_CODE = { id: '1', code: 'sample-code-not-a-real-one', expiresUtc: '2026-12-22T09:40:00Z' };
