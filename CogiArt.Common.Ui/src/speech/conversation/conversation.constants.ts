// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Every threshold of the conversation mode in one place (they are to be measured later), the values of its state, the key that
 * stops an answer and the i18n keys of its hints. UTTERANCE_PAUSE_MS of quiet sends a part to the recognition; a text that does not end
 * a sentence is sent to the app only after OPEN_END_PAUSE_MS; SILENCE_PADDING_MS is the quiet kept before and after the speech
 * of a part. A part is cut after MAX_PART_SECONDS and joined with the next one; a turn longer than MAX_TURN_MS is dropped.
 */
export const Conversation = {
  UTTERANCE_PAUSE_MS: 700,
  OPEN_END_PAUSE_MS: 2000,
  SILENCE_PADDING_MS: 300,
  REOPEN_DELAY_MS: 300,
  STATUS_RETRIES: 2,
  STATUS_RETRY_DELAY_MS: 1000,
  IDLE_END_MS: 120_000,
  MAX_DURATION_MS: 1_800_000,
  MAX_TURN_MS: 120_000,
  MAX_PART_SECONDS: 30,
  PART_MARGIN_SECONDS: 1,
} as const;

export const ConversationStates = {
  OFF: 'off',
  LISTENING: 'listening',
  UNDERSTANDING: 'understanding',
  THINKING: 'thinking',
  SPEAKING: 'speaking',
  AWAITING_CLICK: 'awaiting-click',
} as const;

export const CONVERSATION_STOP_KEY = 'Escape';

export const ConversationKeys = {
  DICTATION_PENDING: 'speech.conversation.dictation-pending',
  ENDED_AWAY: 'speech.conversation.ended-away',
  ENDED_IDLE: 'speech.conversation.ended-idle',
  ENDED_LANGUAGE: 'speech.conversation.ended-language',
  ENDED_LIMIT: 'speech.conversation.ended-limit',
  ENDED_RECOGNITION: 'speech.conversation.ended-recognition',
  ENDED_SIGNED_OUT: 'speech.conversation.ended-signed-out',
  ENDED_TAKEN: 'speech.conversation.ended-taken',
  ENDED_TURN_LIMIT: 'speech.conversation.ended-turn-limit',
  LOCAL_ONLY: 'speech.conversation.local-only',
  SEND_REFUSED: 'speech.conversation.send-refused',
} as const;
