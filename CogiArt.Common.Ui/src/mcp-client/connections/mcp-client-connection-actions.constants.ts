// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The actions of a connection that sit in its actions menu (test and tools stay icon buttons in the row).
 */
export const MCP_CLIENT_CONNECTION_ACTIONS = {
  refresh: 'refresh',
  toggle: 'toggle',
  rename: 'rename',
  secret: 'secret',
  address: 'address',
  remove: 'remove',
} as const;
