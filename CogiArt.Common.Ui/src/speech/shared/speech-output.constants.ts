// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The constants of the voice output: the shortest and longest piece of a streamed answer that is spoken at once, the gap between
 * two pieces, how long the audio of the browser may take to start running before a text is read without a click (AUDIO_RESUME_WAIT_MS)
 * and once the first piece was started (AUDIO_START_LIMIT_MS, longer, because wireless headphones and phones take their time), and the
 * characters that end a sentence or close it.
 */
export const SpeechOutput = {
  MIN_SENTENCE_CHARS: 24,
  MAX_SENTENCE_CHARS: 400,
  SENTENCE_GAP_MS: 120,
  AUDIO_RESUME_WAIT_MS: 400,
  AUDIO_START_LIMIT_MS: 2000,
} as const;

export const SENTENCE_END_CHARACTERS = '.!?\u2026\n';
export const SENTENCE_CLOSING_CHARACTERS = '"\')]\u00bb\u201d\u2019';
