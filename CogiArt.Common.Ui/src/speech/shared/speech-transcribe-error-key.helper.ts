// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The i18n key of the text for a failed transcription: 409 not set up, or by its kind the calm hint that the speech models are
 * still being installed or will be tried again, or that the key of the chosen cloud model is missing, 429 busy, 502 by its kind (no answer or too slow,
 * refused, unreadable answer, the cloud provider failed), 413 too large, 415 and 400 not accepted, status 0 the "the app does not answer" text, any other
 * status the generic text; null for 401, because the session interceptor opens the sign-in page.
 * @param status - HTTP status, 0 when the API was not reachable
 * @param body - The error body the HttpClient gave, of unknown shape
 */
import { errorKeyFor, HttpStatus } from '../../core';
import { SpeechErrorKeys, SpeechStatusKeys } from './speech-error-keys.constants';
import { SpeechFailureKind } from './speech.constants';
import { speechModelInstallKey } from './speech-model-install-key.helper';
import { speechFailureKindOf } from './speech-failure-kind.helper';

const BAD_GATEWAY_KEYS: Readonly<Record<string, string>> = {
  [SpeechFailureKind.UNREACHABLE]: SpeechErrorKeys.UNREACHABLE,
  [SpeechFailureKind.REFUSED]: SpeechErrorKeys.REFUSED,
  [SpeechFailureKind.BAD_ANSWER]: SpeechErrorKeys.BAD_ANSWER,
  [SpeechFailureKind.CLOUD_FAILED]: SpeechErrorKeys.CLOUD_FAILED,
};

const STATUS_KEYS: Readonly<Partial<Record<number, string>>> = {
  [HttpStatus.CONFLICT]: SpeechErrorKeys.NOT_CONFIGURED,
  [HttpStatus.TOO_MANY_REQUESTS]: SpeechErrorKeys.BUSY,
  [HttpStatus.PAYLOAD_TOO_LARGE]: SpeechErrorKeys.TOO_LARGE,
  [HttpStatus.UNSUPPORTED_MEDIA_TYPE]: SpeechErrorKeys.REJECTED,
  [HttpStatus.BAD_REQUEST]: SpeechErrorKeys.REJECTED,
};

export function speechTranscribeErrorKey(status: number, body: unknown): string | null {
  if (status === HttpStatus.UNAUTHORIZED) return null;
  if (status === HttpStatus.CONFLICT) {
    const kind = speechFailureKindOf(body);
    if (kind === SpeechFailureKind.CLOUD_KEY_MISSING) return SpeechStatusKeys.CLOUD_KEY_MISSING;
    return speechModelInstallKey(kind) ?? SpeechErrorKeys.NOT_CONFIGURED;
  }
  if (status === HttpStatus.BAD_GATEWAY) {
    const kind = speechFailureKindOf(body);
    return (kind === null ? undefined : BAD_GATEWAY_KEYS[kind]) ?? errorKeyFor(status, {});
  }
  return errorKeyFor(status, STATUS_KEYS);
}
