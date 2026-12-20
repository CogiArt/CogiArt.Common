// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { RecognisedSpeech } from '../../speech/shared/recognised-speech.interface';
import { SpeechCorrection } from '../../speech/shared/speech-correction.type';
import { SpeechCorrectionOutcome } from '../../speech/shared/speech.constants';
import { KcBarOrigin } from './kc-bar-origin.constants';
import { dictationOrigin, originOfRawText } from './dictation-origin.helper';

const RAW_TEXT = 'raw text';
const UNKNOWN_CORRECTION = 'something-new' as SpeechCorrection;

function speech(correction: SpeechCorrection, beforeCleanup: string | null): RecognisedSpeech {
  return { text: 'spoken text', beforeCleanup, correction };
}

describe('dictationOrigin', () => {
  it.each([
    [SpeechCorrectionOutcome.SKIPPED, null, KcBarOrigin.DICTATED],
    [SpeechCorrectionOutcome.UNCORRECTED_TIMEOUT, null, KcBarOrigin.DICTATED],
    [SpeechCorrectionOutcome.UNCORRECTED_ERROR, null, KcBarOrigin.DICTATED],
    [SpeechCorrectionOutcome.CORRECTED, null, KcBarOrigin.SMOOTHED],
    [SpeechCorrectionOutcome.CORRECTED, RAW_TEXT, KcBarOrigin.SMOOTHED],
    [SpeechCorrectionOutcome.SKIPPED, RAW_TEXT, KcBarOrigin.SMOOTHED],
    [SpeechCorrectionOutcome.UNCORRECTED_TIMEOUT, RAW_TEXT, KcBarOrigin.SMOOTHED],
    [SpeechCorrectionOutcome.UNCORRECTED_ERROR, RAW_TEXT, KcBarOrigin.SMOOTHED],
    [UNKNOWN_CORRECTION, null, KcBarOrigin.SMOOTHED],
    [UNKNOWN_CORRECTION, RAW_TEXT, KcBarOrigin.SMOOTHED],
  ])('correction %j with beforeCleanup %j gives %s', (correction, beforeCleanup, expected) => {
    expect(dictationOrigin(speech(correction, beforeCleanup))).toBe(expected);
  });
});

describe('originOfRawText', () => {
  it('is Dictated, because the text before the model step is the raw recognition', () => {
    expect(originOfRawText()).toBe(KcBarOrigin.DICTATED);
  });
});
