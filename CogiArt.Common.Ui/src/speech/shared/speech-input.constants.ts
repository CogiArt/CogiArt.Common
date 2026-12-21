// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The constants of the speech input of an app's input bar: the longest recording, the speech pause that ends a recording (a
 * preference of the browser), the stored values of the talk mode switch, and the key that is held to talk while the talk mode is
 * on: how long it must be held in a field that already has text before it counts as talking and not as a typed space, and which
 * elements keep the key for themselves (also everything while a dialog is open); the levels of the voice activity of a recording
 * and of speech interruption (speaking over a spoken reply: the raised threshold, how long the speech must last, the moment kept
 * before it, and how long the microphone keeps listening after the reply ended), the stored values of the speech interruption
 * switch, and the hint when a recording held no words.
 */
export const SpeechInput = {
  RECORDING_SECONDS: 30,
  LISTEN_LINGER_MS: 500,
} as const;

export const SpeechPause = {
  DEFAULT_MS: 1000,
  MIN_MS: 500,
  MAX_MS: 3000,
  STEP_MS: 100,
} as const;

export const VoiceActivity = {
  ONSET_RMS: 0.01,
  MIN_ONSET_RMS: 0.002,
  SETTLE_MS: 250,
  SOFT_ONSET_MIN_MS: 300,
  ONSET_ABOVE_NOISE_FACTOR: 10,
  ONSET_PART_OF_LOUDEST: 0.1,
  RELEASE_FACTOR: 0.35,
  PRE_ROLL_MS: 400,
  BARGE_IN_THRESHOLD_FACTOR: 2.5,
  BARGE_IN_RELEASE_FACTOR: 1,
  BARGE_IN_MIN_SPEECH_MS: 400,
} as const;

export const SpeechInputKeys = {
  NOTHING_RECOGNISED: 'assistant.microphone.nothing-recognised',
} as const;

export const BargeInSetting = {
  ON: 'on',
  OFF: 'off',
} as const;

export const TalkModeSetting = {
  ON: 'on',
  OFF: 'off',
} as const;

export const TalkKey = {
  KEY: ' ',
  CANCEL_KEY: 'Escape',
  HOLD_MS: 300,
  MIN_RECORDING_MS: 300,
  OWN_USE_SELECTOR:
    'a, button, input, select, textarea, summary, audio, video, iframe, [contenteditable], [tabindex], [role="dialog"], .modal-open',
} as const;
