// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The app a text asks for when it says nothing else than "go to / open / switch to <app>" or just the app's name; null for every
 * other text, so an order ("<app>, write a letter"), a question or a sentence that merely names an app stays with the app.
 * In doubt it answers null.
 * @param text - The whole text of the field
 * @param apps - The roles the shell can switch to, with the names it gives them
 * @param awaitingAnswer - The app waits for an answer, so a name without a word that says "go there" is that answer
 */
import { KcBarRoleName } from '../kc-bar-role.type';
import {
  KC_SWITCH_CLOSING_WORD,
  KC_SWITCH_FILLER_WORDS,
  KC_SWITCH_MAX_WORDS,
  KC_SWITCH_MISSPELLINGS,
  KC_SWITCH_MOVE_WORDS,
  KC_SWITCH_POLITE_REQUESTS,
} from './kc-switch-command-words.constants';

const WORD = /[\p{L}\p{N}]+/gu;
const ACCENTS = /\p{M}/gu;
const STUTTERED = /(\p{L})\1{2,}/gu;
const QUESTION = /\?\s*$/;

const fold = (text: string): string => text.toLowerCase().normalize('NFD').replace(ACCENTS, '').replace(/ß/g, 'ss').replace(STUTTERED, '$1$1');

const names = (name: string, word: string): boolean => {
  const own = fold(name);
  return word === own || (KC_SWITCH_MISSPELLINGS[own]?.includes(word) ?? false);
};

export function kcSwitchCommandTarget(
  text: string,
  apps: readonly { readonly role: KcBarRoleName; readonly name: string }[],
  awaitingAnswer = false,
): KcBarRoleName | null {
  const folded = fold(text);
  const words = folded.match(WORD) ?? [];
  if (words.length === 0 || words.length > KC_SWITCH_MAX_WORDS) return null;
  const named = words.flatMap((word, at) => apps.filter((app) => names(app.name, word)).map((app) => ({ app, at })));
  if (named.length !== 1) return null;
  const [{ app, at }] = named;
  const others = words.filter((_, index) => index !== at);
  if (!others.every((word) => KC_SWITCH_MOVE_WORDS.has(word) || KC_SWITCH_FILLER_WORDS.has(word))) return null;
  if ((others.length > 0 || awaitingAnswer) && !others.some((word) => KC_SWITCH_MOVE_WORDS.has(word))) return null;
  if (words.length > 1 && words.at(-1) === KC_SWITCH_CLOSING_WORD) return null;
  if (QUESTION.test(folded) && !KC_SWITCH_POLITE_REQUESTS.some((request) => words.join(' ').includes(request))) return null;
  return app.role;
}
