// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export const KC_BAR_GRIP_STEP = 10;
/** While a bar records, how often it looks whether it is still on the screen, and after how many looks in a row without it it is gone. */
export const KC_BAR_HIDDEN_CHECK_MS = 500;
export const KC_BAR_HIDDEN_CHECKS = 2;
export const KC_BAR_PRIMARY_BUTTON = 0;
export const KC_BAR_GRIP_HINT_ID_PREFIX = 'kc-bar-grip-hint-';
export const KC_BAR_SPEECH_HINT_ID_PREFIX = 'kc-bar-speech-hint-';
export const KC_BAR_ROW_ID_PREFIX = 'kc-bar-row-';
export const KC_BAR_TRANSCRIPT_ID_PREFIX = 'kc-bar-transcript-';

export const KcBarGripKey = {
  LEFT: 'ArrowLeft',
  RIGHT: 'ArrowRight',
  UP: 'ArrowUp',
  DOWN: 'ArrowDown',
  HOME: 'Home',
} as const;

export const KC_BAR_GRIP_KEYSHORTCUTS = [KcBarGripKey.LEFT, KcBarGripKey.RIGHT, KcBarGripKey.UP, KcBarGripKey.DOWN, KcBarGripKey.HOME].join(' ');

export const KC_BAR_ESCAPE_KEY = 'Escape';

export const KcBarEscapeScope = { BAR: 'bar', DOCUMENT: 'document' } as const;

export const KC_BAR_PHASE_IDLE = 'idle';
export const KC_BAR_PHASE_RECORDING = 'recording';
export const KC_BAR_PHASE_STARTING = 'starting';
export const KC_BAR_PHASE_SENDING = 'sending';
