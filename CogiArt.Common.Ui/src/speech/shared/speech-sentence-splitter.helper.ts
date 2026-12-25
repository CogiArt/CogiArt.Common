// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Cuts a streamed answer into pieces that are spoken one after the other. A piece ends after a sentence end (. ! ? \u2026 or a
 * line break) that is followed by white space, as soon as the piece has at least MIN_SENTENCE_CHARS characters (so "Dr. Meier"
 * stays together); a piece that reaches MAX_SENTENCE_CHARS without a sentence end is cut at its last space (at the limit when
 * there is none, never inside a surrogate pair). The pieces are contiguous slices of the buffer, a closing quote or bracket
 * and the white space after the end belong to the piece it closes. When the app names token prefixes (KC_SPOKEN_TOKEN_PREFIXES),
 * a sentence end right after one of them (up to three separators between) is no cut when digits follow, and the piece waits when
 * the buffer ends there, so the two halves of a token are never spoken apart; without prefixes there is no such rule. A line that
 * starts with - * or > keeps this sign only together with a digit or a currency sign (the server reads "- 500" as written and takes a
 * bullet out), so a sentence end before the first number of such a line is no cut when the number still fits into the piece, and the
 * piece waits while the line is not complete. With
 * final = false the unfinished part stays in rest, with final = true it is a piece of its own. A piece of white space only is never
 * returned.
 * @param buffer - All text of the answer that was not yet handed out
 * @param final - The answer is complete: the rest is a piece too
 * @param tokenPrefixes - The app's token prefixes whose digits must stay with them; empty for none
 */
import { SENTENCE_CLOSING_CHARACTERS, SENTENCE_END_CHARACTERS, SpeechOutput } from './speech-output.constants';
import { SentenceSplit } from './sentence-split.interface';

const HIGH_SURROGATE_FIRST = 0xd800;
const HIGH_SURROGATE_LAST = 0xdbff;
const SURROGATE_PAIR_LENGTH = 2;
const NEW_LINE = '\n';
const WHITE_SPACE = /\s/;
const DIGIT = /\d/;
const SIGNED_LINE = /^\s*(?:>|[-*]\s)/;
const NUMBER_OR_CURRENCY = /[\p{N}\p{Sc}]/u;
/** What may be the address of a link: it is perhaps not spoken, so a number in it does not count. */
const LINK_ADDRESS = /\]\([^)\s]*\)/g;
const REGEX_SPECIAL = /[.*+?^${}()|[\]\\]/g;
const PREFIX_SEPARATOR = '|';

const prefixPatterns = new Map<string, RegExp>();

const endsWithTokenPrefix = (tokenPrefixes: readonly string[]): RegExp | null => {
  if (tokenPrefixes.length === 0) return null;
  const key = tokenPrefixes.join(PREFIX_SEPARATOR);
  let pattern = prefixPatterns.get(key);
  if (pattern === undefined) {
    const alternatives = tokenPrefixes.map((prefix) => prefix.replace(REGEX_SPECIAL, '\\$&')).join(PREFIX_SEPARATOR);
    pattern = new RegExp(`(?:^|[^\\p{L}\\p{N}])(?:${alternatives})[^\\p{L}\\p{N}]{0,3}$`, 'iu');
    prefixPatterns.set(key, pattern);
  }
  return pattern;
};

const isHighSurrogate = (value: string, index: number): boolean => {
  const code = value.charCodeAt(index);
  return code >= HIGH_SURROGATE_FIRST && code <= HIGH_SURROGATE_LAST;
};

const isBlank = (value: string): boolean => value.trim() === '';

/** Whether a cut at end parts the sign of the line from its first number; null while the rest of the line has to arrive first. */
const partsSignFromNumber = (buffer: string, start: number, end: number, final: boolean): boolean | null => {
  const head = buffer.slice(start, end);
  const line = head.slice(head.lastIndexOf(NEW_LINE) + 1);
  if (!SIGNED_LINE.test(line) || NUMBER_OR_CURRENCY.test(line.replace(LINK_ADDRESS, ''))) return false;
  const limit = start + SpeechOutput.MAX_SENTENCE_CHARS;
  const [rest, ...further] = buffer.slice(end, limit).split(NEW_LINE);
  if (NUMBER_OR_CURRENCY.test(rest)) return true;
  return further.length > 0 || final || buffer.length >= limit ? false : null;
};

const endOfSentence = (buffer: string, start: number, final: boolean, tokenPrefix: RegExp | null): number => {
  const last = Math.min(buffer.length, start + SpeechOutput.MAX_SENTENCE_CHARS);
  for (let index = start; index < last; index++) {
    if (!SENTENCE_END_CHARACTERS.includes(buffer[index])) continue;
    let end = index + 1;
    while (end < buffer.length && SENTENCE_CLOSING_CHARACTERS.includes(buffer[end])) end++;
    if (end - start < SpeechOutput.MIN_SENTENCE_CHARS) continue;
    if (end >= buffer.length || end - start > SpeechOutput.MAX_SENTENCE_CHARS) return -1;
    if (buffer[index] !== NEW_LINE && !WHITE_SPACE.test(buffer[end])) continue;
    while (end < buffer.length && WHITE_SPACE.test(buffer[end])) end++;
    if (tokenPrefix !== null && tokenPrefix.test(buffer.slice(start, index))) {
      if (end >= buffer.length) return -1;
      if (DIGIT.test(buffer[end])) continue;
    }
    const parts = partsSignFromNumber(buffer, start, end, final);
    if (parts === null) return -1;
    if (parts) continue;
    return end;
  }
  return -1;
};

const forcedCut = (buffer: string, start: number): number => {
  const limit = start + SpeechOutput.MAX_SENTENCE_CHARS;
  const space = buffer.lastIndexOf(' ', limit - 1);
  let cut = space > start ? space + 1 : limit;
  if (cut === limit && isHighSurrogate(buffer, cut - 1)) cut--;
  return cut > start ? cut : start + SURROGATE_PAIR_LENGTH;
};

export function splitSentences(buffer: string, final: boolean, tokenPrefixes: readonly string[] = []): SentenceSplit {
  const tokenPrefix = endsWithTokenPrefix(tokenPrefixes);
  const sentences: string[] = [];
  let start = 0;
  while (start < buffer.length) {
    let end = endOfSentence(buffer, start, final, tokenPrefix);
    if (end < 0 && buffer.length - start >= SpeechOutput.MAX_SENTENCE_CHARS) end = forcedCut(buffer, start);
    if (end < 0) break;
    const piece = buffer.slice(start, end);
    if (!isBlank(piece)) sentences.push(piece);
    start = end;
  }
  const rest = buffer.slice(start);
  if (!final) return { sentences, rest };
  if (!isBlank(rest)) sentences.push(rest);
  return { sentences, rest: '' };
}
