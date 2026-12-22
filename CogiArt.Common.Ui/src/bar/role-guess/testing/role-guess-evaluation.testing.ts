// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Evaluation of a set of role cases against guessRole, per language. Every case is judged as at send time.
 * wrongSwitch: the result differs from current and from expected. missedSwitch: expected differs from current but the result is
 * current. rightRole: count of results equal to expected; its ids are the failing cases, those with another result.
 * forbiddenSwitch: a switch although the case is locked or in one of the given categories, or pasted text changed the result.
 * The case format names origins "typed", "dictated" and "pasted"; an unknown origin, role or language throws.
 * @param cases - Parsed JSON array of cases
 * @param noSwitchCategories - Categories in which no switch is allowed at all
 */
import { KC_BAR_ROLE_STYLES } from '../../kc-bar-role.constants';
import { KcBarRoleName } from '../../kc-bar-role.type';
import { KcBarOrigin } from '../../provenance/kc-bar-origin.constants';
import { KcBarRun } from '../../provenance/kc-bar-run.interface';
import { guessRole } from '../guess-role.helper';
import { RoleCaseRun } from './role-case-run.interface';
import { RoleCase } from './role-case.interface';
import { RoleLanguageReport } from './role-language-report.interface';

const ORIGINS: Readonly<Record<string, KcBarRun['origin']>> = {
  typed: KcBarOrigin.TYPED,
  dictated: KcBarOrigin.DICTATED,
  pasted: KcBarOrigin.FOREIGN,
};
const LANGUAGES: readonly string[] = ['de', 'en', 'fr', 'it'];

function toRun(run: RoleCaseRun, id: string): KcBarRun {
  const origin = ORIGINS[run.origin];
  if (origin === undefined) throw new Error(`${id}: unknown origin ${run.origin}`);
  return { origin, text: run.text };
}

function toRole(name: string, id: string): KcBarRoleName {
  if (!(name in KC_BAR_ROLE_STYLES)) throw new Error(`${id}: unknown role ${name}`);
  return name as KcBarRoleName;
}

function answer(entry: RoleCase, runs: readonly KcBarRun[]): KcBarRoleName {
  return guessRole(
    runs,
    { current: toRole(entry.current, entry.id), locked: entry.locked, manual: null, atSend: true },
    entry.available.map((name) => toRole(name, entry.id)),
  ).role;
}

function judge(cases: readonly RoleCase[], noSwitchCategories: readonly string[]): RoleLanguageReport {
  const wrong: string[] = [];
  const missed: string[] = [];
  const failing: string[] = [];
  const forbidden: string[] = [];
  for (const entry of cases) {
    const runs = entry.runs.map((run) => toRun(run, entry.id));
    const current = toRole(entry.current, entry.id);
    const expected = toRole(entry.expected, entry.id);
    const result = answer(entry, runs);
    const own = runs.filter((run) => run.origin !== KcBarOrigin.FOREIGN);
    if (result !== expected) failing.push(entry.id);
    if (result !== current && result !== expected) wrong.push(entry.id);
    if (expected !== current && result === current) missed.push(entry.id);
    const switched = result !== current && (entry.locked || noSwitchCategories.includes(entry.category));
    const steered = own.length !== runs.length && answer(entry, own) !== result;
    if (switched || steered) forbidden.push(entry.id);
  }
  const metric = (ids: string[]) => ({ count: ids.length, ids });
  return {
    total: cases.length,
    wrongSwitch: metric(wrong),
    missedSwitch: metric(missed),
    rightRole: { count: cases.length - failing.length, ids: failing },
    forbiddenSwitch: forbidden,
  };
}

export function evaluateRoleCases(
  cases: readonly RoleCase[],
  noSwitchCategories: readonly string[],
): Record<string, RoleLanguageReport> {
  const unknown = cases.find((entry) => !LANGUAGES.includes(entry.language));
  if (unknown) throw new Error(`${unknown.id}: unknown language ${unknown.language}`);
  return Object.fromEntries(
    LANGUAGES.map((language) => [language, cases.filter((entry) => entry.language === language)])
      .filter(([, entries]) => entries.length > 0)
      .map(([language, entries]) => [language as string, judge(entries as RoleCase[], noSwitchCategories)]),
  );
}
