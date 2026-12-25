// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Texts the speech cards show but every app words itself, because they name the app's start script, its configuration key, example
 * names, where its data goes or where its voice runs; each app's language files must contain them (check with missingRequiredAppKeys).
 */
export const SPEECH_REQUIRED_APP_KEYS: readonly string[] = [
  'settings.speech.privacy',
  'settings.speech.cleanup.not-configured',
  'settings.speech.glossary.intro',
  'settings.speech.glossary.mishearings-hint',
  'settings.speech.microphone.hint',
  'speech.status.unreachable',
  'settings.speech.voice-privacy',
  'settings.speech.voice-replies-hint',
  'settings.speech.voice-unreachable',
  'speech.voice-error.voice-not-installed',
];

/** Texts an app may add: without one the speech cards show nothing in its place. */
export const SPEECH_OPTIONAL_APP_KEYS: readonly string[] = ['settings.speech.cleanup.not-configured-details'];
