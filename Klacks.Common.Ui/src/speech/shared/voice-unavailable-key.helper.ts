// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The i18n key of the quiet hint for a voice that cannot speak and will not come by itself: speech is switched off, the voice model
 * is not installed, the speech service does not answer, refused or answered unreadably, or the app runs without a local speech
 * service. It reuses the failure texts of a spoken reply. null for a ready voice, for the models that are still being installed
 * (those have their own calm hint) and for every unknown reason.
 * @param reason - The reason of the voice route, or null when it named none
 */
import { SpeechVoiceErrorKeys } from './speech-voices.constants';
import { SpeechFailureKind, SynthesisFailure } from './speech.constants';

const KEYS: Readonly<Record<string, string>> = {
  [SynthesisFailure.NOT_CONFIGURED]: SpeechVoiceErrorKeys.NOT_CONFIGURED,
  [SynthesisFailure.VOICE_NOT_INSTALLED]: SpeechVoiceErrorKeys.VOICE_NOT_INSTALLED,
  [SpeechFailureKind.UNREACHABLE]: SpeechVoiceErrorKeys.UNREACHABLE,
  [SpeechFailureKind.REFUSED]: SpeechVoiceErrorKeys.REFUSED,
  [SpeechFailureKind.BAD_ANSWER]: SpeechVoiceErrorKeys.BAD_ANSWER,
  [SynthesisFailure.NO_LOCAL_SERVICE]: SpeechVoiceErrorKeys.NO_LOCAL_SERVICE,
};

export function voiceUnavailableKey(reason: string | null | undefined): string | null {
  return typeof reason === 'string' && Object.hasOwn(KEYS, reason) ? KEYS[reason] : null;
}
