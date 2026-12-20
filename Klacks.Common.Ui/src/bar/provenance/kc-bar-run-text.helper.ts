// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Helpers on ordered runs: the text they spell and the part of them between two text positions.
 * @param runs - Ordered runs of a field text
 * @param from - Start position in the text (inclusive)
 * @param to - End position in the text (exclusive)
 */
import { KcBarRun } from './kc-bar-run.interface';

export function runsText(runs: readonly KcBarRun[]): string {
  return runs.map((run) => run.text).join('');
}

export function sliceRuns(runs: readonly KcBarRun[], from: number, to: number): KcBarRun[] {
  const result: KcBarRun[] = [];
  let offset = 0;
  for (const run of runs) {
    const runStart = offset;
    const runEnd = offset + run.text.length;
    offset = runEnd;
    const start = Math.max(from, runStart);
    const end = Math.min(to, runEnd);
    if (start < end) {
      result.push({ origin: run.origin, text: run.text.slice(start - runStart, end - runStart) });
    }
  }
  return result;
}
