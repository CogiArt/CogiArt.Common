// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Optional hooks of the app around the speech input of its input bar (KC_SPEECH_INPUT_HOOKS).
 * @param beforeRecording - Runs right before a recording starts, e.g. to stop a voice that reads an answer aloud
 */
export interface KcSpeechInputHooks {
  beforeRecording(): void;
}
