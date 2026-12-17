// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The preference keys of the speech input in this browser; the preference store puts the app's prefix in front of each.
 */
import { KcStorageKey } from '../../core';

export const SpeechStorageKeys = {
  AUDIO_INPUT_DEVICE: 'audio-input-device',
  AUDIO_INPUT_LABEL: 'audio-input-label',
  BARGE_IN: 'barge-in',
  SPEECH_PAUSE_MS: 'speech-pause-ms',
  TALK_MODE: 'talk-mode',
} as const satisfies Record<string, KcStorageKey>;
