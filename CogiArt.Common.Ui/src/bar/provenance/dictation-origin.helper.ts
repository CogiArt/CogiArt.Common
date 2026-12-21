// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Origin of every dictation from the library microphone for the provenance of the bar: always Dictated, whatever the correction outcome,
 * because the person sees and corrects the text before sending it.
 * @param _speech - The recognition result; its correction outcome and text before the model step do not change the origin
 */
import { RecognisedSpeech } from '../../speech/shared/recognised-speech.interface';
import { KcBarOrigin } from './kc-bar-origin.constants';
import { KcBarOrigin as KcBarOriginType } from './kc-bar-origin.type';

export function dictationOrigin(_speech: RecognisedSpeech): KcBarOriginType {
  return KcBarOrigin.DICTATED;
}
