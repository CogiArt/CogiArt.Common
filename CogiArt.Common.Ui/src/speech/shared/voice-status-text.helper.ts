// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The i18n key of the one-line text for the state of the voice: ready, or the reason it is not (not set up, the voice model is
 * not installed, the speech models are still being installed or will be tried again, the service does not answer, the service refused or answered unreadably, the app runs without a local speech service). The text for "not known" is for a
 * state that could not be read.
 * @param status - The answer of the voice route; null when it is not known
 */
import { SpeechModelKeys } from './speech-error-keys.constants';
import { SpeechVoiceErrorKeys, VoiceStatusKeys } from './speech-voices.constants';
import { SpeechFailureKind, SynthesisFailure } from './speech.constants';
import { VoiceStatus } from './voice-status.interface';

const REASON_KEYS: Readonly<Record<string, string>> = {
  [SynthesisFailure.VOICE_NOT_INSTALLED]: SpeechVoiceErrorKeys.VOICE_NOT_INSTALLED,
  [SpeechFailureKind.MODELS_INSTALLING]: SpeechModelKeys.INSTALLING,
  [SpeechFailureKind.MODELS_INSTALL_RETRYING]: SpeechModelKeys.RETRYING,
  [SpeechFailureKind.MODELS_INSTALL_NEEDS_ADMIN_KEY]: SpeechModelKeys.NEEDS_ADMIN_KEY,
  [SpeechFailureKind.MODELS_INSTALL_REFUSED]: SpeechModelKeys.REFUSED,
  [SpeechFailureKind.MODELS_NOT_INSTALLED]: SpeechModelKeys.MISSING,
  [SpeechFailureKind.UNREACHABLE]: VoiceStatusKeys.UNREACHABLE,
  [SpeechFailureKind.REFUSED]: VoiceStatusKeys.REFUSED,
  [SpeechFailureKind.BAD_ANSWER]: VoiceStatusKeys.REFUSED,
  [SynthesisFailure.NO_LOCAL_SERVICE]: VoiceStatusKeys.NO_LOCAL_SERVICE,
};

export function voiceStatusTextKey(status: VoiceStatus | null): string {
  if (status === null) return VoiceStatusKeys.UNKNOWN;
  if (status.ready) return VoiceStatusKeys.READY;
  return (status.reason === null ? undefined : REASON_KEYS[status.reason]) ?? VoiceStatusKeys.NOT_CONFIGURED;
}
