// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The demo texts of the phases of the speech input (idle, starting, recording, sending), and the keys of the three sentences of
 * the demo answer the voice reads aloud.
 */
export const DEMO_SPEECH_PHASE_KEYS: Readonly<Record<string, string>> = {
  idle: 'demo.speech.phase.idle',
  starting: 'demo.speech.phase.starting',
  recording: 'demo.speech.phase.recording',
  sending: 'demo.speech.phase.sending',
};

export const DEMO_ANSWER_KEYS: readonly string[] = ['demo.speech.voice.answer-1', 'demo.speech.voice.answer-2', 'demo.speech.voice.answer-3'];
