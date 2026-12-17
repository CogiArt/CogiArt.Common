// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The speech routes below the app's API base (KC_API_BASE).
 */
export const SpeechRoutes = {
  GLOSSARY: '/speech/glossary',
  SETTINGS: '/speech/settings',
  STATUS: '/speech/status',
  TRANSCRIBE: '/speech/transcribe',
} as const;
