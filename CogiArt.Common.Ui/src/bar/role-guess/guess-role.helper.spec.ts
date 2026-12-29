// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { KcBarOrigin } from '../provenance/kc-bar-origin.constants';
import { KcBarRun } from '../provenance/kc-bar-run.interface';
import { KcBarRole } from '../kc-bar-role.constants';
import { KcBarRoleName } from '../kc-bar-role.type';
import { guessRole } from './guess-role.helper';
import { KcRoleGuessReason } from './kc-role-guess-reason.constants';
import { KcRoleState } from './kc-role-state.interface';

const ALL: readonly KcBarRoleName[] = [KcBarRole.LISTEN, KcBarRole.WRITE, KcBarRole.CONDUCT];

const typed = (text: string): KcBarRun => ({ origin: KcBarOrigin.TYPED, text });
const dictated = (text: string): KcBarRun => ({ origin: KcBarOrigin.DICTATED, text });
const foreign = (text: string): KcBarRun => ({ origin: KcBarOrigin.FOREIGN, text });

const state = (overrides: Partial<KcRoleState> = {}): KcRoleState => ({
  current: KcBarRole.LISTEN,
  locked: false,
  manual: null,
  atSend: true,
  ...overrides,
});

const roleOf = (runs: KcBarRun[], overrides: Partial<KcRoleState> = {}): KcBarRoleName =>
  guessRole(runs, state(overrides), ALL).role;

describe('guessRole', () => {
  it('returns_the_role_the_switch_flag_and_the_reason', () => {
    expect(guessRole([typed('Write to Anna')], state(), ALL)).toEqual({
      role: KcBarRole.WRITE,
      switches: true,
      reason: KcRoleGuessReason.ACT,
    });
  });

  it('keeps_the_current_role_without_own_words', () => {
    expect(guessRole([], state(), ALL).reason).toBe(KcRoleGuessReason.NO_OWN_WORDS);
    expect(guessRole([foreign('Write to me and remind me')], state(), ALL)).toEqual({
      role: KcBarRole.LISTEN,
      switches: false,
      reason: KcRoleGuessReason.NO_OWN_WORDS,
    });
  });

  it('never_lets_foreign_text_steer', () => {
    expect(roleOf([foreign('Remember that the payment is due. '), typed('Write to Anna')])).toBe(KcBarRole.WRITE);
    expect(roleOf([typed('Invoice '), foreign('write to us')], { current: KcBarRole.CONDUCT })).toBe(KcBarRole.CONDUCT);
  });

  it.each([
    [KcBarOrigin.TYPED, true],
    [KcBarOrigin.DICTATED, true],
    [KcBarOrigin.HEARD, false],
    [KcBarOrigin.FOREIGN, false],
  ])('lets_a_%s_text_switch_the_role_%s', (origin, switches) => {
    expect(guessRole([{ origin, text: 'Write to Anna' }], state(), ALL).switches).toBe(switches);
  });

  it('lets_a_lock_beat_the_guess', () => {
    expect(guessRole([typed('Remind me tomorrow')], state({ locked: true }), ALL)).toEqual({
      role: KcBarRole.LISTEN,
      switches: false,
      reason: KcRoleGuessReason.LOCKED,
    });
  });

  it('lets_a_manual_choice_beat_the_guess_and_the_lock', () => {
    expect(guessRole([typed('Write to Anna')], state({ manual: KcBarRole.CONDUCT, locked: true }), ALL)).toEqual({
      role: KcBarRole.CONDUCT,
      switches: true,
      reason: KcRoleGuessReason.MANUAL,
    });
  });

  it('ignores_a_manual_choice_that_is_not_available', () => {
    expect(guessRole([typed('Write to Anna')], state({ manual: KcBarRole.CONDUCT }), [KcBarRole.LISTEN, KcBarRole.WRITE]).role).toBe(
      KcBarRole.WRITE,
    );
  });

  it('never_guesses_an_unavailable_role', () => {
    expect(guessRole([typed('Remind me tomorrow')], state(), [KcBarRole.LISTEN, KcBarRole.WRITE])).toEqual({
      role: KcBarRole.LISTEN,
      switches: false,
      reason: KcRoleGuessReason.UNAVAILABLE,
    });
  });

  it('freezes_after_the_first_sentence', () => {
    expect(roleOf([typed('Find the invoice. Remind me and write to Anna')], { current: KcBarRole.WRITE })).toBe(KcBarRole.LISTEN);
  });

  it('freezes_after_the_word_limit', () => {
    const long = 'Write to Anna that the garden looks very nice in the early spring';
    expect(roleOf([typed(`${long} and remind me`)])).toBe(KcBarRole.WRITE);
  });

  it('does_not_end_the_sentence_at_an_abbreviation_or_a_date', () => {
    expect(roleOf([typed('Dr. Sample, remember that Anna is ill')])).toBe(KcBarRole.CONDUCT);
    expect(roleOf([typed('Am 3. Mai erinnere mich an Tim')])).toBe(KcBarRole.CONDUCT);
  });

  it('waits_for_the_end_of_a_typed_word_while_typing', () => {
    expect(roleOf([typed('Write')], { atSend: false })).toBe(KcBarRole.LISTEN);
    expect(roleOf([typed('Write ')], { atSend: false })).toBe(KcBarRole.WRITE);
    expect(roleOf([typed('Write')])).toBe(KcBarRole.WRITE);
  });

  it('takes_the_last_word_of_a_dictated_piece_as_complete', () => {
    expect(roleOf([dictated('write')], { atSend: false })).toBe(KcBarRole.WRITE);
  });

  it('separates_dictated_pieces_that_carry_no_spaces', () => {
    expect(roleOf([dictated('remind'), dictated('me tomorrow')])).toBe(KcBarRole.CONDUCT);
  });

  it('reads_accents_and_apostrophes_leniently', () => {
    expect(roleOf([dictated('ecris a madame exemple')])).toBe(KcBarRole.WRITE);
    expect(roleOf([typed("Qu'est-ce que Paul a dit")], { current: KcBarRole.WRITE })).toBe(KcBarRole.LISTEN);
  });

  it('tells_asking_me_from_telling_someone', () => {
    expect(roleOf([typed('Tell me when the shop opens')], { current: KcBarRole.WRITE })).toBe(KcBarRole.LISTEN);
    expect(roleOf([typed('Tell Tim I will be late')])).toBe(KcBarRole.WRITE);
  });

  it('reads_a_document_for_someone_as_an_order_to_write', () => {
    expect(roleOf([typed('An email to Tim please')])).toBe(KcBarRole.WRITE);
  });

  it('joins_an_order_with_a_calendar_entry_to_conduct', () => {
    expect(roleOf([typed('Invite Anna and put it in the calendar')])).toBe(KcBarRole.CONDUCT);
    expect(guessRole([typed('Put it in the calendar')], state(), ALL).reason).toBe(KcRoleGuessReason.UNSURE);
  });

  it.each([
    'Thank you very much',
    'Confirm',
    'Cancel',
    'Conferma',
    'Annulla',
    'Bestätige',
    'Why?',
    'Can you make it shorter?',
    'Geht das kürzer?',
  ])('never_switches_on_%s', (text) => {
    for (const current of ALL) expect(roleOf([typed(text)], { current })).toBe(current);
  });

  it.each([
    'Antwort von der Bank',
    'Frage an dich',
    'Teile der Rechnung fehlen',
    "Conferma dell'ordine",
    'Demande de congé',
    'Mail von Anna Beispiel',
    'Email from Tim',
    'Message from the landlord',
  ])('does_not_take_the_noun_for_an_order_to_write_in_%s', (text) => {
    for (const current of ALL) expect(roleOf([typed(text)], { current })).toBe(current);
  });

  it.each([
    ['Cerca le mail di Anna e di Luca', KcBarRole.LISTEN],
    ['Di che cosa parla la mail?', KcBarRole.LISTEN],
    ["Di' a Luca che arrivo tardi", KcBarRole.WRITE],
    ['Could you email Tom that I accept?', KcBarRole.WRITE],
    ['Thank Anna for the flowers', KcBarRole.WRITE],
    ['Confirm the date to Anna', KcBarRole.WRITE],
    ['Hi Tim, are you free on Friday?', KcBarRole.WRITE],
    ['Hallo Tim, erinnere mich bitte nochmal daran', KcBarRole.WRITE],
    ['Hey, so, what is on today?', KcBarRole.LISTEN],
    ['Non dimenticare il latte', KcBarRole.CONDUCT],
    ['Quando scade?', KcBarRole.LISTEN],
    ["J'ai besoin de l'adresse de Luc", KcBarRole.LISTEN],
  ])('reads_%s_the_same_from_every_role', (text, expected) => {
    for (const current of ALL) expect(roleOf([typed(text)], { current })).toBe(expected);
  });

  it('keeps_the_current_role_when_unsure', () => {
    expect(guessRole([typed('The garden')], state({ current: KcBarRole.CONDUCT }), ALL).reason).toBe(KcRoleGuessReason.UNSURE);
  });
});
