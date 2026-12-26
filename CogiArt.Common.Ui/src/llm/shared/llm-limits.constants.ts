// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The limits of the LLM routes the dialogs check before sending, the default priority of a new provider and the number of log rows
 * the page shows (SYNC_LOG_LIMIT) and the server keeps (SYNC_LOG_KEPT).
 */
export const LlmLimits = {
  MODEL_ID_MAX_LENGTH: 100,
  API_MODEL_ID_MAX_LENGTH: 100,
  MODEL_NAME_MAX_LENGTH: 200,
  API_KEY_MAX_LENGTH: 800,
  BASE_URL_MAX_LENGTH: 500,
  PROVIDER_ID_MAX_LENGTH: 50,
  PROVIDER_NAME_MAX_LENGTH: 100,
  API_VERSION_MAX_LENGTH: 50,
  PRIORITY_MIN: 1,
  PRIORITY_MAX: 100,
  PRIORITY_DEFAULT: 10,
  SYNC_LOG_LIMIT: 20,
  SYNC_LOG_KEPT: 200,
  /** A card offers its search field only for a list longer than this. */
  SEARCH_ABOVE_ENTRIES: 8,
} as const;

export const PROVIDER_ID_PATTERN = /^[A-Za-z0-9_-]+$/;
export const API_VERSION_PATTERN = /^[A-Za-z0-9._-]+$/;

export const MODEL_ID_PATTERN = /^(?!\s*\.+\s*$)[^/]+$/;
export const MODEL_ID_SLASH_REPLACEMENT = '-';
