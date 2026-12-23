// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import de from '../i18n/de.json';
import en from '../i18n/en.json';
import fr from '../i18n/fr.json';
import it_ from '../i18n/it.json';
import { KC_HANDOVER_FAILURE_KEYS, KC_HANDOVER_NAMELESS_KEY } from './kc-hand-over-failure-keys.constants';
import { KC_SWITCH_FAILED_KEY, KC_SWITCH_FAILURE_KEYS, KC_SWITCH_NAMELESS_KEY } from './kc-switch-failure-keys.constants';

const LONGEST = 28;
const KEYS = [
  ...new Set([...Object.values(KC_HANDOVER_FAILURE_KEYS), KC_HANDOVER_NAMELESS_KEY, ...Object.values(KC_SWITCH_FAILURE_KEYS), KC_SWITCH_FAILED_KEY, KC_SWITCH_NAMELESS_KEY]),
] as string[];
const CATALOGUES: readonly (readonly [string, Record<string, string>])[] = [
  ['de', de],
  ['en', en],
  ['fr', fr],
  ['it', it_],
];

describe('failure texts of the bar', () => {
  it.each(CATALOGUES)('fit into the bar in %s: short and without an app name', (_language, texts) => {
    expect(KEYS.filter((key) => !texts[key] || texts[key].length > LONGEST || texts[key].includes('{{'))).toEqual([]);
  });

  it.each(CATALOGUES)('have a long form in %s for the title and screen readers', (_language, texts) => {
    expect(KEYS.filter((key) => !(texts[key + '-detail']?.length > texts[key].length))).toEqual([]);
  });
});
