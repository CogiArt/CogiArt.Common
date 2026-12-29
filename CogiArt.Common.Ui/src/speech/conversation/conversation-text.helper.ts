// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Reads recognised words for the conversation mode. endsSentence is true after a full stop, a question or an exclamation mark,
 * not after an ellipsis, which the recognition writes for a voice that trails off. isFillerOnly is true when a text holds
 * nothing but hesitation sounds; they are sounds, not words of one language, so there is one set for all languages.
 */
const SENTENCE_END = /[.!?]["'»“”)\]]*$/;
const ELLIPSIS_END = /(\.\.\.|…)["'»“”)\]]*$/;
const WORD = /[\p{L}\p{N}]+/gu;
const FILLER = /^(ä+h*m*|ö+h*m*|e+u*h+m*|u+h+m*|u+m+|h+m+|m+h+m*)$/;

export function endsSentence(text: string): boolean {
  const trimmed = text.trim();
  return SENTENCE_END.test(trimmed) && !ELLIPSIS_END.test(trimmed);
}

export function isFillerOnly(text: string): boolean {
  return (text.toLowerCase().match(WORD) ?? []).every((word) => FILLER.test(word));
}
