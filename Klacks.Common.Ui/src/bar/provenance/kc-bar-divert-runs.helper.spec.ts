// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { KcBarOrigin } from './kc-bar-origin.constants';
import { KcBarRun } from './kc-bar-run.interface';
import { divertRuns } from './kc-bar-divert-runs.helper';
import { runsText } from './kc-bar-run-text.helper';

const RUNS: readonly KcBarRun[] = [
  { origin: KcBarOrigin.TYPED, text: 'ab' },
  { origin: KcBarOrigin.DICTATED, text: 'cd' },
  { origin: KcBarOrigin.FOREIGN, text: 'ef' },
];

function summary(runs: readonly KcBarRun[]): string[] {
  return runs.map((run) => `${run.origin}:${run.text}`);
}

function perCharacterOrigins(runs: readonly KcBarRun[]): string[] {
  return runs.flatMap((run) => Array.from(run.text, () => run.origin));
}

describe('divertRuns', () => {
  it('splits the runs at the insertion point and keeps every origin', () => {
    const parts = divertRuns(RUNS, 'abc', 'def');

    expect(summary(parts.beforeRuns)).toEqual(['Typed:ab', 'Dictated:c']);
    expect(summary(parts.afterRuns)).toEqual(['Dictated:d', 'Foreign:ef']);
  });

  it.each([0, 1, 2, 3, 4, 5, 6])('concatenates to the text before and after at caret %i', (caret) => {
    const text = runsText(RUNS);
    const parts = divertRuns(RUNS, text.slice(0, caret), text.slice(caret));

    expect(runsText(parts.beforeRuns)).toBe(text.slice(0, caret));
    expect(runsText(parts.afterRuns)).toBe(text.slice(caret));
    expect(perCharacterOrigins([...parts.beforeRuns, ...parts.afterRuns])).toEqual(perCharacterOrigins(RUNS));
  });

  it('gives no runs for an empty part', () => {
    const parts = divertRuns(RUNS, '', '');

    expect(parts.beforeRuns).toEqual([]);
    expect(parts.afterRuns).toEqual([]);
  });

  it('leaves out what lies between the parts when the text between them is replaced', () => {
    const parts = divertRuns(RUNS, 'a', 'ef');

    expect(summary(parts.beforeRuns)).toEqual(['Typed:a']);
    expect(summary(parts.afterRuns)).toEqual(['Foreign:ef']);
  });

  it('fails closed to one Foreign run when the runs do not spell the text before', () => {
    const parts = divertRuns(RUNS, 'xyz', 'ef');

    expect(summary(parts.beforeRuns)).toEqual(['Foreign:xyz']);
    expect(summary(parts.afterRuns)).toEqual(['Foreign:ef']);
  });

  it('fails closed to one Foreign run when the runs do not spell the text after', () => {
    const parts = divertRuns(RUNS, 'ab', 'xyz');

    expect(summary(parts.beforeRuns)).toEqual(['Typed:ab']);
    expect(summary(parts.afterRuns)).toEqual(['Foreign:xyz']);
  });

  it('fails closed when a part is longer than the runs', () => {
    const parts = divertRuns(RUNS, 'abcdefgh', 'abcdefgh');

    expect(summary(parts.beforeRuns)).toEqual(['Foreign:abcdefgh']);
    expect(summary(parts.afterRuns)).toEqual(['Foreign:abcdefgh']);
  });

  it('fails closed for any text when there are no runs', () => {
    const parts = divertRuns([], 'ab', 'cd');

    expect(summary(parts.beforeRuns)).toEqual(['Foreign:ab']);
    expect(summary(parts.afterRuns)).toEqual(['Foreign:cd']);
  });

  it('returns frozen runs that do not alias the input', () => {
    const parts = divertRuns(RUNS, 'ab', 'cdef');

    expect(Object.isFrozen(parts.beforeRuns[0])).toBe(true);
    expect(parts.beforeRuns[0]).not.toBe(RUNS[0]);
  });
});
