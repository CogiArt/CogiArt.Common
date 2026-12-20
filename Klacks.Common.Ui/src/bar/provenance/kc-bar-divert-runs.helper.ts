// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Splits the origin runs of a field at a diverted insertion: the runs of the words before it and of the words after it. Fails closed: a
 * part the runs cannot reproduce exactly becomes one Foreign run of its text, so no origin is ever claimed for text the runs do not spell.
 * @param runs - The runs the tracker holds at the moment of the divert
 * @param before - The words before the insertion point
 * @param after - The words after the insertion point
 */
import { KcBarDivertRuns } from './kc-bar-divert-runs.interface';
import { KcBarOrigin } from './kc-bar-origin.constants';
import { KcBarRun } from './kc-bar-run.interface';
import { runsText, sliceRuns } from './kc-bar-run-text.helper';

export function divertRuns(runs: readonly KcBarRun[], before: string, after: string): KcBarDivertRuns {
  const total = runsText(runs).length;
  return {
    beforeRuns: partRuns(runs, 0, before.length, before),
    afterRuns: partRuns(runs, total - after.length, total, after),
  };
}

function partRuns(runs: readonly KcBarRun[], from: number, to: number, expected: string): readonly KcBarRun[] {
  if (expected.length === 0) {
    return [];
  }

  const part = from < 0 ? [] : sliceRuns(runs, from, to);
  if (runsText(part) === expected) {
    return part.map((run) => Object.freeze({ origin: run.origin, text: run.text }));
  }

  return [Object.freeze({ origin: KcBarOrigin.FOREIGN, text: expected })];
}
