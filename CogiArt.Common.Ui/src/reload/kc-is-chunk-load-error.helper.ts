// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * True for the browser's error of a part of the app that could not be loaded with import(): after an update the old file names are
 * gone. The texts are the ones of Chromium, Firefox and Safari.
 * @param error - What a navigation or an import() failed with
 */
const CHUNK_LOAD_MESSAGES = [
  'Failed to fetch dynamically imported module',
  'error loading dynamically imported module',
  'Importing a module script failed',
];

export function kcIsChunkLoadError(error: unknown): boolean {
  return error instanceof Error && CHUNK_LOAD_MESSAGES.some((message) => error.message.includes(message));
}
