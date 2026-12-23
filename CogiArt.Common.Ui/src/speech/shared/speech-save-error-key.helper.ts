// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The i18n key of the text for a refused save of the speech settings. A 400 is told apart by the field the API names in the
 * "errors" of its problem details (Engine or $.engine, ReplyVoice, RecognitionModel); only the field name is read, never a text.
 * 413 gives the "too large" text, status 0 the "the app does not answer" text, any other status the generic text; null for 401,
 * because the session interceptor opens the sign-in page.
 * @param status - HTTP status, 0 when the API was not reachable
 * @param body - The error body the HttpClient gave, of unknown shape
 */
import { errorKeyFor, hasProblemDetailsKey, HttpStatus, problemTitle } from '../../core';
import { SpeechSaveErrorKeys } from './speech-error-keys.constants';

const MANAGED_TITLE = 'speechManagedElsewhere';

const FIELD_KEYS: readonly (readonly [string, string])[] = [
  ['Engine', SpeechSaveErrorKeys.ENGINE],
  ['$.engine', SpeechSaveErrorKeys.ENGINE],
  ['ReplyVoice', SpeechSaveErrorKeys.VOICE],
  ['RecognitionModel', SpeechSaveErrorKeys.MODEL],
];

const STATUS_KEYS: Readonly<Partial<Record<number, string>>> = {
  [HttpStatus.BAD_REQUEST]: SpeechSaveErrorKeys.INVALID,
  [HttpStatus.PAYLOAD_TOO_LARGE]: SpeechSaveErrorKeys.TOO_LARGE,
};

export function speechSaveErrorKey(status: number, body: unknown): string | null {
  if (status === HttpStatus.UNAUTHORIZED) return null;
  if (status === HttpStatus.CONFLICT && problemTitle(body) === MANAGED_TITLE) return SpeechSaveErrorKeys.MANAGED;
  if (status === HttpStatus.BAD_REQUEST) {
    const named = FIELD_KEYS.find(([field]) => hasProblemDetailsKey(body, field));
    if (named) return named[1];
  }
  return errorKeyFor(status, STATUS_KEYS);
}
