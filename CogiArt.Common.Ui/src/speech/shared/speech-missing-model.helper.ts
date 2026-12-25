// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Texts and sizes of the models the speech service does not have. A model with no name of its own shows its id.
 * @param id - The model id
 * @param failure - Why the last attempt failed
 * @param bytes - The size of the download
 */
import { RecognitionModel, SpeechModelFailure, VOICE_MODEL_ID } from './speech.constants';
import { SpeechModelFailureName } from './speech-missing-model.type';

const BYTES_PER_MEGABYTE = 1_000_000;

const NAME_KEYS: Readonly<Record<string, string>> = {
  [RecognitionModel.PARAKEET]: 'settings.speech.model-parakeet',
  [RecognitionModel.RIBBON]: 'settings.speech.model-ribbon',
  [VOICE_MODEL_ID]: 'settings.speech.models.voice',
};

const FAILURE_KEYS: Readonly<Record<SpeechModelFailureName, string>> = {
  [SpeechModelFailure.SERVICE_ERROR]: 'settings.speech.models.failure.service',
  [SpeechModelFailure.UNREACHABLE]: 'settings.speech.models.failure.unreachable',
  [SpeechModelFailure.NEEDS_ADMIN_KEY]: 'settings.speech.models.failure.admin-key',
  [SpeechModelFailure.REFUSED]: 'settings.speech.models.failure.refused',
  [SpeechModelFailure.UNKNOWN_MODEL]: 'settings.speech.models.failure.unknown-model',
};

export function missingModelNameKey(id: string): string {
  return NAME_KEYS[id] ?? id;
}

export function missingModelFailureKey(failure: SpeechModelFailureName): string {
  return FAILURE_KEYS[failure];
}

export function megabytes(bytes: number): number {
  return Math.round(bytes / BYTES_PER_MEGABYTE);
}
