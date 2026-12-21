// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The full localStorage keys of the speech input under the test prefix, for specs that read or seed the browser store directly.
 */
import { TEST_STORAGE_PREFIX } from './kc-test-config.testing';

export const TestStorageKeys = {
  AUDIO_INPUT_DEVICE: `${TEST_STORAGE_PREFIX}audio-input-device`,
  AUDIO_INPUT_LABEL: `${TEST_STORAGE_PREFIX}audio-input-label`,
  SPEECH_PAUSE_MS: `${TEST_STORAGE_PREFIX}speech-pause-ms`,
  TALK_MODE: `${TEST_STORAGE_PREFIX}talk-mode`,
} as const;
