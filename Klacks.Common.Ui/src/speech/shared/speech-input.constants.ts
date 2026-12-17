// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The constants of the speech input of an app's input bar: the longest recording, the speech pause that ends a recording (a
 * preference of the browser), the stored values of the talk mode switch, and the key that is held to talk while the talk mode is
 * on: how long it must be held in a field that already has text before it counts as talking and not as a typed space, and which
 * elements keep the key for themselves (also everything while a dialog is open).
 */
export const SpeechInput = {
  RECORDING_SECONDS: 30,
} as const;

export const SpeechPause = {
  DEFAULT_MS: 1000,
  MIN_MS: 500,
  MAX_MS: 3000,
  STEP_MS: 100,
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
