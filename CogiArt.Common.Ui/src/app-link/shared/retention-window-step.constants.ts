// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/** The protected window of a shorter keeping time: its kind, the words of its proof dialog and the route it proves. */
export const KC_RETENTION_WINDOW_STEP = 'retention-shorten';

export const KC_RETENTION_SHORTEN_ACTION = {
  text: 'app-link.retention.shorten-message',
  button: 'app-link.retention.shorten-confirm',
} as const;

export const KC_RETENTION_ROUTE = '/conversation-retention';
