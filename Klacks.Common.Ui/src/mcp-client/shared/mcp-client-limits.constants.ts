// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The numbers of the McpClient cards: the longest key and name the API accepts, the audit rows per page and how many characters of an
 * HMAC the audit shows.
 */
export const McpClientLimits = {
  KEY_MAX_LENGTH: 12,
  NAME_MAX_LENGTH: 60,
  AUDIT_PAGE_SIZE: 20,
  HMAC_SHOWN_LENGTH: 8,
} as const;
