// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Whether a failed transcription means that the local speech service did not answer: 502 with the kind Unreachable. The server
 * answers this kind only for a local model (a cloud model fails as CloudFailed or CloudKeyMissing and never reaches the local
 * service), so it never stands for a cloud model.
 * @param status - HTTP status, 0 when the API was not reachable
 * @param body - The error body the HttpClient gave, of unknown shape
 */
import { HttpStatus } from '../../core';
import { SpeechFailureKind } from './speech.constants';
import { speechFailureKindOf } from './speech-failure-kind.helper';

export function isLocalUnreachable(status: number, body: unknown): boolean {
  return status === HttpStatus.BAD_GATEWAY && speechFailureKindOf(body) === SpeechFailureKind.UNREACHABLE;
}
