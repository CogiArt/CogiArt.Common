// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Every threshold of the conversation mode in one place (they are to be measured later), the values of its state, the key that
 * ends it and the i18n keys of its hints. UTTERANCE_PAUSE_MS of quiet sends a part to the recognition; a text that does not end
 * a sentence is sent to the app only after OPEN_END_PAUSE_MS; SILENCE_PADDING_MS is the quiet kept before and after the speech
 * of a part.
 */
export const Conversation = {
  UTTERANCE_PAUSE_MS: 700,
  OPEN_END_PAUSE_MS: 2000,
  SILENCE_PADDING_MS: 300,
  REOPEN_DELAY_MS: 300,
  IDLE_END_MS: 120_000,
  MAX_DURATION_MS: 1_800_000,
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

export const CONVERSATION_END_KEY = 'Escape';

export const ConversationKeys = {
  ENDED_IDLE: 'speech.conversation.ended-idle',
  ENDED_LIMIT: 'speech.conversation.ended-limit',
  SEND_REFUSED: 'speech.conversation.send-refused',
} as const;
