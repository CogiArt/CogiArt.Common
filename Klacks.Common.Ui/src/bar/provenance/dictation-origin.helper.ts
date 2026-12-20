// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Decides the origin of recognised speech for the provenance of the bar: only the raw recognition counts as Dictated,
 * everything a model touched (or that cannot be shown to be untouched) is Smoothed, so the decision fails closed.
 * @param speech - The recognition result with its correction outcome and the text before the model step
 */
import { RecognisedSpeech } from '../../speech/shared/recognised-speech.interface';
import { SpeechCorrectionOutcome } from '../../speech/shared/speech.constants';
import { KcBarOrigin } from './kc-bar-origin.constants';
import { KcBarOrigin as KcBarOriginType } from './kc-bar-origin.type';

const RAW_OUTCOMES: readonly string[] = [
  SpeechCorrectionOutcome.SKIPPED,
  SpeechCorrectionOutcome.UNCORRECTED_TIMEOUT,
  SpeechCorrectionOutcome.UNCORRECTED_ERROR,
];

export function dictationOrigin(speech: RecognisedSpeech): KcBarOriginType {
  const isRaw = speech.beforeCleanup === null && RAW_OUTCOMES.includes(speech.correction);
  return isRaw ? KcBarOrigin.DICTATED : KcBarOrigin.SMOOTHED;
}

export function originOfRawText(): KcBarOriginType {
  return KcBarOrigin.DICTATED;
}
