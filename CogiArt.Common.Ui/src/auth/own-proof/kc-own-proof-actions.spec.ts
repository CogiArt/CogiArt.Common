// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import de from '../i18n/de.json';
import en from '../i18n/en.json';
import fr from '../i18n/fr.json';
import it_ from '../i18n/it.json';
import { KC_OWN_PROOF_ACTIONS } from './kc-own-proof-actions.constants';

describe('the actions of the own proof', () => {
  const catalogues: Readonly<Record<string, string>>[] = [de, en, fr, it_];

  it.each(Object.entries(KC_OWN_PROOF_ACTIONS))('%s has a text and a button name in every language', (_, action) => {
    for (const catalogue of catalogues) {
      expect(catalogue[action.text]).toBeTruthy();
      expect(catalogue[action.button]).toBeTruthy();
    }
  });
});
