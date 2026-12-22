// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Which role the act in an opening asks for, or null when the words do not say. It looks for the act (order, question,
 * reminder, salutation), never for the topic.
 * @param opening - Opening words of the person's own text
 */
import { KcBarRole } from '../kc-bar-role.constants';
import { KcBarRoleName } from '../kc-bar-role.type';
import { RoleOpening } from './role-opening.interface';
import { KC_ROLE_GREETING_NAME_WORDS, KC_ROLE_SHORT_REPLY_WORDS } from './role-recognition.constants';
import { RoleToken } from './role-token.interface';
import {
  KC_ROLE_ADDRESSEE_PREPOSITIONS,
  KC_ROLE_ASK_ME_OPENINGS,
  KC_ROLE_CALENDAR_VERBS,
  KC_ROLE_CONTENT_MARKERS,
  KC_ROLE_DEFINITE_ARTICLES,
  KC_ROLE_DOCUMENT_NOUNS,
  KC_ROLE_FILLERS,
  KC_ROLE_GREETINGS,
  KC_ROLE_INDEFINITE_ARTICLES,
  KC_ROLE_JOINERS,
  KC_ROLE_LETTER_OPENINGS,
  KC_ROLE_MAKE_VERBS,
  KC_ROLE_MEMORY_OPENINGS,
  KC_ROLE_NEED_OPENINGS,
  KC_ROLE_NOUN_PREPOSITIONS,
  KC_ROLE_PREPOSITIONS,
  KC_ROLE_QUESTION_OPENINGS,
  KC_ROLE_REMINDER_INFINITIVES,
  KC_ROLE_REMINDERS,
  KC_ROLE_REPLY_WORDS,
  KC_ROLE_REQUESTS,
  KC_ROLE_REVISION_WORDS,
  KC_ROLE_SALUTATIONS,
  KC_ROLE_SEARCH_INFINITIVES,
  KC_ROLE_SEARCH_OPENINGS,
  KC_ROLE_SEARCH_VERBS,
  KC_ROLE_SPEECH_ACT_VERBS,
  KC_ROLE_SPEAKER_WORDS,
  KC_ROLE_TELL_VERBS,
  KC_ROLE_TITLES,
  KC_ROLE_WRITE_INFINITIVES,
  KC_ROLE_WRITE_MESSAGE_VERBS,
  KC_ROLE_WRITE_VERBS,
} from './role-words.constants';

type Phrases = readonly (readonly string[])[];

const CLAUSE_PUNCTUATION = /[,;]/;
const CONTENT_PUNCTUATION = /:/;
const APOSTROPHE = /['’]/;

const phraseLength = (words: readonly string[], at: number, phrases: Phrases): number =>
  phrases.find((phrase) => phrase.every((word, i) => words[at + i] === word))?.length ?? 0;

const contains = (words: readonly string[], phrases: Phrases): boolean => words.some((_, at) => phraseLength(words, at, phrases) > 0);

function skip(words: readonly string[], at: number, phrases: Phrases): number {
  let position = at;
  for (let length = phraseLength(words, position, phrases); length > 0; length = phraseLength(words, position, phrases)) {
    position += length;
  }
  return position;
}

function mainPart(tokens: readonly RoleToken[]): readonly RoleToken[] {
  const end = tokens.findIndex(
    (token, i) => CONTENT_PUNCTUATION.test(token.after) || (i > 0 && KC_ROLE_CONTENT_MARKERS.has(token.word)),
  );
  return end < 0 ? tokens : tokens.slice(0, end + 1);
}

function clauseStarts(tokens: readonly RoleToken[]): number[] {
  const starts = [0];
  tokens.forEach((token, i) => {
    const elided = i > 0 && APOSTROPHE.test(tokens[i - 1].after);
    if (KC_ROLE_JOINERS.has(token.word) && !elided) starts.push(i + 1);
    else if (CLAUSE_PUNCTUATION.test(token.after)) starts.push(i + 1);
  });
  return starts;
}

function needed(words: readonly string[], at: number): KcBarRoleName | null {
  const length = phraseLength(words, at, KC_ROLE_NEED_OPENINGS);
  if (length === 0) return null;
  if (KC_ROLE_DEFINITE_ARTICLES.has(words[at + length])) return KcBarRole.LISTEN;
  const document = KC_ROLE_INDEFINITE_ARTICLES.has(words[at + length]) && words.slice(at + length + 1).some((noun) => KC_ROLE_DOCUMENT_NOUNS.has(noun));
  return document ? KcBarRole.WRITE : null;
}

function namesDocumentForSomeone(words: readonly string[], at: number): boolean {
  return (
    KC_ROLE_INDEFINITE_ARTICLES.has(words[at]) &&
    KC_ROLE_DOCUMENT_NOUNS.has(words[at + 1]) &&
    KC_ROLE_ADDRESSEE_PREPOSITIONS.has(words[at + 2])
  );
}

function ordersText(words: readonly string[], at: number, first: boolean): boolean {
  const word = words[at];
  if (KC_ROLE_NOUN_PREPOSITIONS.has(words[at + 1])) return false;
  if (KC_ROLE_WRITE_VERBS.has(word) || (first && KC_ROLE_WRITE_MESSAGE_VERBS.has(word))) return true;
  return KC_ROLE_SPEECH_ACT_VERBS.has(word) && words.slice(at + 1).some((object) => !KC_ROLE_REPLY_WORDS.has(object));
}

function orderAt(words: readonly string[], at: number, first: boolean): KcBarRoleName | null {
  if (phraseLength(words, at, KC_ROLE_MEMORY_OPENINGS) > 0) return KcBarRole.CONDUCT;
  if (ordersText(words, at, first)) return KcBarRole.WRITE;
  const word = words[at];
  if (KC_ROLE_SEARCH_VERBS.has(word) || phraseLength(words, at, KC_ROLE_SEARCH_OPENINGS) > 0) return KcBarRole.LISTEN;
  const tells = KC_ROLE_TELL_VERBS.has(word) || (first && word === 'di' && words[at + 1] === 'a');
  if (tells && words.length > at + 1) {
    return KC_ROLE_SPEAKER_WORDS.has(words[at + 1]) ? KcBarRole.LISTEN : KcBarRole.WRITE;
  }
  if (first && namesDocumentForSomeone(words, at)) return KcBarRole.WRITE;
  if (KC_ROLE_MAKE_VERBS.has(word) && words.slice(at + 1).some((noun) => KC_ROLE_DOCUMENT_NOUNS.has(noun))) return KcBarRole.WRITE;
  return needed(words, at);
}

function requestedAct(words: readonly string[]): KcBarRoleName | null {
  if (words.some((word) => KC_ROLE_REMINDER_INFINITIVES.has(word))) return KcBarRole.CONDUCT;
  for (const word of words) {
    if (KC_ROLE_WRITE_INFINITIVES.has(word)) return KcBarRole.WRITE;
    if (KC_ROLE_SEARCH_INFINITIVES.has(word)) return KcBarRole.LISTEN;
  }
  return null;
}

function greetsByName(opening: RoleOpening, greeting: number): boolean {
  if (greeting === 0) return false;
  const words = opening.tokens.map((token) => token.word);
  const named = opening.tokens
    .slice(greeting, greeting + KC_ROLE_GREETING_NAME_WORDS)
    .findIndex((token) => CLAUSE_PUNCTUATION.test(token.after));
  if (named < 0 || words.length <= greeting + named + 1) return false;
  return words
    .slice(greeting, greeting + named + 1)
    .every((_, i) => !asks(words, greeting + i) && skip(words, greeting + i, KC_ROLE_FILLERS) === greeting + i && orderAt(words, greeting + i, true) === null);
}

function asks(words: readonly string[], head: number): boolean {
  const question = KC_ROLE_PREPOSITIONS.has(words[head]) ? head + 1 : head;
  return phraseLength(words, head, KC_ROLE_ASK_ME_OPENINGS) > 0 || phraseLength(words, question, KC_ROLE_QUESTION_OPENINGS) > 0;
}

export function findRoleAct(opening: RoleOpening): KcBarRoleName | null {
  const words = opening.tokens.map((token) => token.word);
  if (phraseLength(words, 0, KC_ROLE_SALUTATIONS) > 0) return KcBarRole.WRITE;

  const greeting = phraseLength(words, 0, KC_ROLE_GREETINGS);
  const main = mainPart(opening.tokens);
  const mainWords = main.map((token) => token.word);
  if (greeting > 0 && (KC_ROLE_TITLES.has(words[greeting]) || greetsByName(opening, greeting))) return KcBarRole.WRITE;
  if (contains(mainWords, KC_ROLE_REMINDERS)) return KcBarRole.CONDUCT;

  const starts = clauseStarts(main);
  const orders = starts
    .map((start) => {
      const afterGreeting = start === 0 ? greeting : start;
      const unfilled = skip(words, afterGreeting, KC_ROLE_FILLERS);
      const request = phraseLength(words, unfilled, KC_ROLE_REQUESTS);
      const at = skip(words, unfilled + request, KC_ROLE_FILLERS);
      return orderAt(words, at, start === 0) ?? (request > 0 ? requestedAct(mainWords.slice(at)) : null);
    });
  const kinds = new Set(orders.filter((order) => order !== null));
  const entersCalendar = starts.some((start) => start > 0 && KC_ROLE_CALENDAR_VERBS.has(words[skip(words, start, KC_ROLE_FILLERS)]));
  if (kinds.has(KcBarRole.CONDUCT) || kinds.size > 1 || (kinds.size === 1 && entersCalendar)) return KcBarRole.CONDUCT;
  if (orders[0]) return orders[0];

  const head = skip(words, greeting, KC_ROLE_FILLERS);
  if (words.some((_, at) => at >= head && phraseLength(words, at, KC_ROLE_LETTER_OPENINGS) > 0)) return KcBarRole.WRITE;
  const unrecognisedRequest = phraseLength(words, head, KC_ROLE_REQUESTS) > 0;
  const revision = words.length <= KC_ROLE_SHORT_REPLY_WORDS && words.some((word) => KC_ROLE_REVISION_WORDS.has(word));
  const question = words.length > 1 && !unrecognisedRequest && !revision && (opening.question || asks(words, head));
  return question ? KcBarRole.LISTEN : ([...kinds][0] ?? null);
}
