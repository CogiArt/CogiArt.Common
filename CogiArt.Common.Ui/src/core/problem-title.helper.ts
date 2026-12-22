// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Reads the "title" of the problem details of a refused request; null when the body has no text title.
 * @param body - The error body the HttpClient gave, of unknown shape
 */
const TITLE_FIELD = 'title';

export function problemTitle(body: unknown): string | null {
  if (typeof body !== 'object' || body === null) return null;
  const title: unknown = (body as Record<string, unknown>)[TITLE_FIELD];
  return typeof title === 'string' ? title : null;
}
