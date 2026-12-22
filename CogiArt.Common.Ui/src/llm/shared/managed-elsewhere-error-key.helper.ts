// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Names the i18n key of the text for a change the API refused because the entry is managed at a linked source: a 409 whose
 * problem details carry the title "llmManagedElsewhere". Every other 409 gives null, so the caller keeps its own text.
 * @param status - HTTP status of the failed request
 * @param body - The error body the HttpClient gave, of unknown shape
 */
import { HttpStatus, problemTitle } from '../../core';

export const MANAGED_ELSEWHERE_TITLE = 'llmManagedElsewhere';
export const MANAGED_ELSEWHERE_KEY = 'ai-settings.provider.error.managed-elsewhere';

export function managedElsewhereErrorKey(status: number, body: unknown): string | null {
  return status === HttpStatus.CONFLICT && problemTitle(body) === MANAGED_ELSEWHERE_TITLE ? MANAGED_ELSEWHERE_KEY : null;
}
