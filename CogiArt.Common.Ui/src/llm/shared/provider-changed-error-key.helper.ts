// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Names the i18n key of the text for a save the API refused because the entry was changed meanwhile: a 409 whose problem details
 * carry the title "llmProviderChanged". Every other answer gives null, so the caller keeps its own text.
 * @param status - HTTP status of the failed request
 * @param body - The error body the HttpClient gave, of unknown shape
 */
import { HttpStatus, problemTitle } from '../../core';

const PROVIDER_CHANGED_TITLE = 'llmProviderChanged';
const PROVIDER_CHANGED_KEY = 'ai-settings.provider.error.changed-meanwhile';

export function providerChangedErrorKey(status: number, body: unknown): string | null {
  return status === HttpStatus.CONFLICT && problemTitle(body) === PROVIDER_CHANGED_TITLE ? PROVIDER_CHANGED_KEY : null;
}
