// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { RoleCase } from './testing/role-case.interface';
import { evaluateRoleCases } from './testing/role-guess-evaluation.testing';

const entry = (id: string, text: string, overrides: Partial<RoleCase> = {}): RoleCase => ({
  id,
  language: 'en',
  category: 'write',
  runs: [{ text, origin: 'typed' }],
  current: 'listen',
  locked: false,
  available: ['listen', 'write', 'conduct'],
  expected: 'write',
  ...overrides,
});

describe('evaluateRoleCases', () => {
  it('counts_right_wrong_and_missed_switches_with_the_failing_ids', () => {
    const report = evaluateRoleCases(
      [
        entry('right', 'Write to Anna'),
        entry('missed', 'The garden'),
        entry('wrong', 'Remind me tomorrow'),
        entry('other', 'Write to Anna', { current: 'conduct', expected: 'listen' }),
      ],
      [],
    )['en'];

    expect(report.total).toBe(4);
    expect(report.rightRole).toEqual({ count: 1, ids: ['missed', 'wrong', 'other'] });
    expect(report.missedSwitch).toEqual({ count: 1, ids: ['missed'] });
    expect(report.wrongSwitch).toEqual({ count: 2, ids: ['wrong', 'other'] });
  });

  it('lists_a_switch_in_a_category_without_switches', () => {
    const report = evaluateRoleCases([entry('short', 'Write to Anna', { category: 'short-reply' })], ['short-reply'])['en'];

    expect(report.forbiddenSwitch).toEqual(['short']);
  });

  it.each([
    ['origin', entry('x', 'a', { runs: [{ text: 'a', origin: 'spoken' }] })],
    ['role', entry('x', 'a', { expected: 'sing' })],
    ['language', entry('x', 'a', { language: 'es' })],
  ])('throws_on_an_unknown_%s', (name, broken) => {
    expect(() => evaluateRoleCases([broken], [])).toThrow(`unknown ${name}`);
  });
});
