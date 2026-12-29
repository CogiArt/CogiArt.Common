// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The part of a field text that may steer the role: the person's own words up to the first sentence end or the word limit.
 * @param runs - Ordered runs of the field text; foreign runs are left out
 * @param atSend - False while typing, so that an unfinished typed word at the end is not read yet
 */
import { KcBarOrigin } from '../provenance/kc-bar-origin.constants';
import { KcBarRun } from '../provenance/kc-bar-run.interface';
import { RoleOpening } from './role-opening.interface';
import { KC_ROLE_OPENING_WORDS } from './role-recognition.constants';
import { RoleToken } from './role-token.interface';
import { KC_ROLE_ABBREVIATIONS, KC_ROLE_GREETINGS } from './role-words.constants';

const WORD = /[\p{L}\p{N}]+/gu;
const ACCENTS = /\p{M}/gu;
const SENTENCE_END = /[.!?](\s|$)/;
const ABBREVIATION_DOT = /^\./;
const DIGITS = /^\p{N}+$/u;
const ENDS_IN_WORD = /[\p{L}\p{N}]$/u;

const SPOKEN: ReadonlySet<string | undefined> = new Set([KcBarOrigin.DICTATED, KcBarOrigin.HEARD]);

const fold = (text: string): string => text.toLowerCase().normalize('NFD').replace(ACCENTS, '').replace(/ß/g, 'ss');

function ownText(runs: readonly KcBarRun[]): string {
  return runs.reduce((text, run, index) => {
    if (run.origin === KcBarOrigin.FOREIGN) return `${text} `;
    const boundary = SPOKEN.has(run.origin) || SPOKEN.has(runs[index - 1]?.origin);
    return boundary && ENDS_IN_WORD.test(text) && ENDS_IN_WORD.test(run.text.charAt(0)) ? `${text} ${run.text}` : text + run.text;
  }, '');
}

function tokenize(text: string): RoleToken[] {
  const matches = [...text.matchAll(WORD)];
  return matches.map((match, index) => ({
    word: match[0],
    after: text.slice(match.index + match[0].length, matches[index + 1]?.index ?? text.length),
  }));
}

function endsSentence(token: RoleToken): boolean {
  if (!SENTENCE_END.test(token.after)) return false;
  const abbreviated = token.word.length === 1 || DIGITS.test(token.word) || KC_ROLE_ABBREVIATIONS.has(token.word);
  return !(abbreviated && ABBREVIATION_DOT.test(token.after));
}

function sentenceLength(tokens: readonly RoleToken[]): number {
  const end = tokens.findIndex(endsSentence);
  return end < 0 ? tokens.length : end + 1;
}

const isBareGreeting = (tokens: readonly RoleToken[]): boolean =>
  KC_ROLE_GREETINGS.some((greeting) => greeting.length === tokens.length && greeting.every((word, i) => tokens[i].word === word));

export function readRoleOpening(runs: readonly KcBarRun[], atSend: boolean): RoleOpening {
  const text = fold(ownText(runs));
  let tokens = tokenize(text);
  const typing = !atSend && runs.at(-1)?.origin === KcBarOrigin.TYPED && ENDS_IN_WORD.test(text);
  if (typing) tokens = tokens.slice(0, -1);
  const first = sentenceLength(tokens);
  if (first < tokens.length && isBareGreeting(tokens.slice(0, first))) tokens = tokens.slice(first);
  const sentence = tokens.slice(0, sentenceLength(tokens));
  const opening = sentence.slice(0, KC_ROLE_OPENING_WORDS);
  return { tokens: opening, question: opening.at(-1)?.after.includes('?') ?? false };
}
