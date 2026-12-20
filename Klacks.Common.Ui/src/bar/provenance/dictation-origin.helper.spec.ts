// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { RecognisedSpeech } from '../../speech/shared/recognised-speech.interface';
import { SpeechCorrection } from '../../speech/shared/speech-correction.type';
import { SpeechCorrectionOutcome } from '../../speech/shared/speech.constants';
import { KcBarOrigin } from './kc-bar-origin.constants';
import { dictationOrigin } from './dictation-origin.helper';

const RAW_TEXT = 'raw text';
const UNKNOWN_CORRECTION = 'something-new' as SpeechCorrection;

function speech(correction: SpeechCorrection, beforeCleanup: string | null): RecognisedSpeech {
  return { text: 'spoken text', beforeCleanup, correction };
}

describe('dictationOrigin', () => {
  it.each([
    [SpeechCorrectionOutcome.SKIPPED, null],
    [SpeechCorrectionOutcome.SKIPPED, RAW_TEXT],
    [SpeechCorrectionOutcome.UNCORRECTED_TIMEOUT, null],
    [SpeechCorrectionOutcome.UNCORRECTED_TIMEOUT, RAW_TEXT],
    [SpeechCorrectionOutcome.UNCORRECTED_ERROR, null],
    [SpeechCorrectionOutcome.UNCORRECTED_ERROR, RAW_TEXT],
    [SpeechCorrectionOutcome.CORRECTED, null],
    [SpeechCorrectionOutcome.CORRECTED, RAW_TEXT],
    [UNKNOWN_CORRECTION, null],
    [UNKNOWN_CORRECTION, RAW_TEXT],
  ])('correction %j with beforeCleanup %j gives Dictated', (correction, beforeCleanup) => {
    expect(dictationOrigin(speech(correction, beforeCleanup))).toBe(KcBarOrigin.DICTATED);
  });
});
