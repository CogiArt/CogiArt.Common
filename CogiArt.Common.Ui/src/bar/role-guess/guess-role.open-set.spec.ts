// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import de from './testing/open-set/de.json';
import en from './testing/open-set/en.json';
import fr from './testing/open-set/fr.json';
import it_ from './testing/open-set/it.json';
import { RoleCase } from './testing/role-case.interface';
import { evaluateRoleCases } from './testing/role-guess-evaluation.testing';

const MIN_CASES_PER_LANGUAGE = 30;
const PERCENT = 100;
const MAX_WRONG_SWITCH_PERCENT = 3;
const MIN_RIGHT_ROLE_PERCENT = 85;
const NO_SWITCH_CATEGORIES = ['short-reply', 'letter-inside'];
const LANGUAGES = ['de', 'en', 'fr', 'it'];

const cases: RoleCase[] = [...de, ...en, ...fr, ...it_];
const reports = evaluateRoleCases(cases, NO_SWITCH_CATEGORIES);

describe('role guess on the open set', () => {
  it('has_unique_ids', () => {
    expect(new Set(cases.map((entry) => entry.id)).size).toBe(cases.length);
  });

  describe.each(LANGUAGES)('%s', (language) => {
    const report = reports[language];

    it('has_enough_cases', () => {
      expect(report.total).toBeGreaterThanOrEqual(MIN_CASES_PER_LANGUAGE);
    });

    it('never_switches_inside_a_letter_by_a_short_reply_or_by_pasted_text', () => {
      expect(report.forbiddenSwitch).toEqual([]);
    });

    it('switches_wrongly_at_most_three_times_in_a_hundred', () => {
      expect((report.wrongSwitch.count * PERCENT) / report.total, report.wrongSwitch.ids.join()).toBeLessThanOrEqual(
        MAX_WRONG_SWITCH_PERCENT,
      );
    });

    it('has_the_right_role_at_least_85_times_in_a_hundred', () => {
      expect((report.rightRole.count * PERCENT) / report.total, report.rightRole.ids.join()).toBeGreaterThanOrEqual(
        MIN_RIGHT_ROLE_PERCENT,
      );
    });
  });
});
