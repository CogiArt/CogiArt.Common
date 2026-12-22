// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Guesses which role a text in the bar is meant for, without model, network or DOM. A manual choice beats a lock, a lock
 * beats the guess; without a clear act, for a short reply or for a role that is not available the current role stays.
 * The result depends only on the arguments: it reads only the opening of the person's own words, so later text does not
 * change it. While typing, an unfinished word is not read. Input-method composition is the caller's part: it must not apply
 * a new result between compositionstart and compositionend.
 * @param runs - Ordered runs of the field text
 * @param state - Role in front, lock, manual choice and whether the text is being sent
 * @param roles - Roles that are available now
 */
import { KcBarRoleName } from '../kc-bar-role.type';
import { KcBarRun } from '../provenance/kc-bar-run.interface';
import { KcRoleGuessReason } from './kc-role-guess-reason.constants';
import { KcRoleGuessReason as Reason } from './kc-role-guess-reason.type';
import { KcRoleGuess } from './kc-role-guess.interface';
import { KcRoleState } from './kc-role-state.interface';
import { findRoleAct } from './role-act.helper';
import { readRoleOpening } from './role-opening.helper';
import { RoleOpening } from './role-opening.interface';
import { KC_ROLE_SHORT_REPLY_WORDS } from './role-recognition.constants';
import { KC_ROLE_MEMORY_OPENINGS, KC_ROLE_REPLY_WORDS, KC_ROLE_YES_NO } from './role-words.constants';

function isShortReply({ tokens }: RoleOpening): boolean {
  const words = tokens.map((token) => token.word).join(' ');
  if (tokens.length > KC_ROLE_SHORT_REPLY_WORDS || KC_ROLE_MEMORY_OPENINGS.some((phrase) => words.includes(phrase.join(' ')))) return false;
  return KC_ROLE_YES_NO.has(tokens[0].word) || tokens.every((token) => KC_ROLE_REPLY_WORDS.has(token.word));
}

export function guessRole(runs: readonly KcBarRun[], state: KcRoleState, roles: readonly KcBarRoleName[]): KcRoleGuess {
  const answer = (role: KcBarRoleName, reason: Reason): KcRoleGuess => ({ role, switches: role !== state.current, reason });

  if (state.manual !== null && roles.includes(state.manual)) return answer(state.manual, KcRoleGuessReason.MANUAL);
  if (state.locked) return answer(state.current, KcRoleGuessReason.LOCKED);
  const opening = readRoleOpening(runs, state.atSend);
  if (opening.tokens.length === 0) return answer(state.current, KcRoleGuessReason.NO_OWN_WORDS);
  if (isShortReply(opening)) return answer(state.current, KcRoleGuessReason.SHORT_REPLY);
  const act = findRoleAct(opening);
  if (act === null) return answer(state.current, KcRoleGuessReason.UNSURE);
  return roles.includes(act) ? answer(act, KcRoleGuessReason.ACT) : answer(state.current, KcRoleGuessReason.UNAVAILABLE);
}
