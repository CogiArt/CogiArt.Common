// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The words of a text that only asks for another app, German, English, French and Italian together, lower case without accents
 * and with "ss" for sharp s. A move word says "go there"; a filler word may stand around it and means nothing alone. Everything
 * else makes the text one for the app. The misspellings of the app names are listed one by one on purpose: a rule by edit distance
 * would also take "Doktor", "victor" or "radio". That list is the one place where the library knows how the apps are called;
 * the names themselves come from the shell.
 */
const list = (words: string): ReadonlySet<string> => new Set(words.split(' '));

export const KC_SWITCH_MOVE_WORDS = list(
  'zu zum nach offne offnen oeffne oeffnen wechsle wechsel wechsele wechseln geh gehe gehen ' +
    'open go switch to ' +
    'ouvre ouvrez ouvrir va vas aller allez passe passer ' +
    'apri aprire vai vado andare andiamo passa passare portami',
);

export const KC_SWITCH_FILLER_WORDS = list(
  'bitte mal jetzt dann schnell wieder zuruck hey ok okay ich will mochte wurde gerne gern mir mich uns bring bringe in ins die der das app ' +
    'kannst konntest du ' +
    'i want would like d can could you please now me take the app back ' +
    'je veux voudrais j aimerais tu peux vous pouvez pourrais moi stp svp s il te plait dans sur vers a au l application maintenant emmene amene ' +
    'voglio vorrei puoi potresti su nel per favore piacere ora adesso ad al app applicazione mi porta',
);

export const KC_SWITCH_POLITE_REQUESTS: readonly string[] = ['kannst du', 'konntest du', 'can you', 'could you', 'peux tu', 'pouvez vous', 'pourrais tu', 'puoi', 'potresti'];

export const KC_SWITCH_MISSPELLINGS: Readonly<Record<string, readonly string[]>> = {
  auditus: ['auditis', 'auditos', 'auditur', 'oditus'],
  dictor: ['dictur', 'dictus', 'diktor', 'diktur', 'diktus', 'dicktor'],
  ratio: ['ratjo', 'rathio'],
  visus: ['wisus', 'vissus', 'visos'],
};

export const KC_SWITCH_CLOSING_WORD = 'zu';
export const KC_SWITCH_MAX_WORDS = 8;
