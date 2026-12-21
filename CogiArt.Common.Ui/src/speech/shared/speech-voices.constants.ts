// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The voices the owner can choose for spoken replies (the voice ids of the local speech service), the default voice, the i18n keys
 * of the one-line state of the voice and of the failures of a spoken reply, and the key of the sample sentence.
 */
import { SpeechVoiceOption } from './speech-voice-option.interface';

export const DEFAULT_REPLY_VOICE = 'supertonic:F1';

export const SPEECH_VOICE_OPTIONS: readonly SpeechVoiceOption[] = [
  { id: 'supertonic:F1', labelKey: 'settings.speech.voice-f1' },
  { id: 'supertonic:F2', labelKey: 'settings.speech.voice-f2' },
  { id: 'supertonic:F3', labelKey: 'settings.speech.voice-f3' },
  { id: 'supertonic:F4', labelKey: 'settings.speech.voice-f4' },
  { id: 'supertonic:F5', labelKey: 'settings.speech.voice-f5' },
  { id: 'supertonic:M1', labelKey: 'settings.speech.voice-m1' },
  { id: 'supertonic:M2', labelKey: 'settings.speech.voice-m2' },
  { id: 'supertonic:M3', labelKey: 'settings.speech.voice-m3' },
  { id: 'supertonic:M4', labelKey: 'settings.speech.voice-m4' },
  { id: 'supertonic:M5', labelKey: 'settings.speech.voice-m5' },
];

export const VoiceStatusKeys = {
  READY: 'settings.speech.voice-ready',
  UNKNOWN: 'settings.speech.voice-unknown',
  NOT_CONFIGURED: 'settings.speech.voice-not-configured',
  UNREACHABLE: 'settings.speech.voice-unreachable',
  REFUSED: 'settings.speech.voice-refused',
  NO_LOCAL_SERVICE: 'settings.speech.voice-no-local-service',
} as const;

export const SpeechVoiceErrorKeys = {
  NOT_CONFIGURED: 'speech.voice-error.not-configured',
  VOICE_NOT_INSTALLED: 'speech.voice-error.voice-not-installed',
  BUSY: 'speech.voice-error.busy',
  UNREACHABLE: 'speech.voice-error.unreachable',
  REFUSED: 'speech.voice-error.refused',
  BAD_ANSWER: 'speech.voice-error.bad-answer',
  REJECTED: 'speech.voice-error.rejected',
  NO_LOCAL_SERVICE: 'speech.voice-error.no-local-service',
} as const;

export const SAMPLE_TEXT_KEY = 'settings.speech.voice-sample-text';
