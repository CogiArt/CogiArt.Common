// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Keeps the text of a field as ordered runs, each run carrying the origin of its characters, so that foreign text can never pass as typed.
 * @param replace start, end - Range of the field text to replace (clamped to the text, swapped when reversed)
 * @param replace inserted, origin - The new text and the origin of every character of it
 * @param reset text, origin - The whole new field text and its origin
 * @param restore snapshot - Runs taken earlier with snapshot()
 */
import { KcBarOrigin } from './kc-bar-origin.type';
import { KcBarRun } from './kc-bar-run.interface';

function copyRuns(runs: readonly KcBarRun[]): readonly KcBarRun[] {
  return runs.map((run) => Object.freeze({ origin: run.origin, text: run.text }));
}

function normalise(runs: readonly KcBarRun[]): KcBarRun[] {
  const result: KcBarRun[] = [];
  for (const run of runs) {
    if (run.text.length === 0) {
      continue;
    }
    const last = result[result.length - 1];
    if (last !== undefined && last.origin === run.origin) {
      result[result.length - 1] = { origin: last.origin, text: last.text + run.text };
    } else {
      result.push({ origin: run.origin, text: run.text });
    }
  }
  return result;
}

function clampPosition(position: number, length: number): number {
  if (Number.isNaN(position)) {
    return 0;
  }
  return Math.min(Math.max(Math.trunc(position), 0), length);
}

function sliceRuns(runs: readonly KcBarRun[], from: number, to: number): KcBarRun[] {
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

export class KcBarRunTracker {
  private current: readonly KcBarRun[] = [];

  text(): string {
    return this.current.map((run) => run.text).join('');
  }

  runs(): readonly KcBarRun[] {
    return copyRuns(this.current);
  }

  replace(start: number, end: number, inserted: string, origin: KcBarOrigin): void {
    const length = this.text().length;
    const first = clampPosition(start, length);
    const second = clampPosition(end, length);
    const from = Math.min(first, second);
    const to = Math.max(first, second);
    this.current = normalise([
      ...sliceRuns(this.current, 0, from),
      { origin, text: inserted },
      ...sliceRuns(this.current, to, length),
    ]);
  }

  reset(text: string, origin: KcBarOrigin): void {
    this.current = normalise([{ origin, text }]);
  }

  snapshot(): readonly KcBarRun[] {
    return copyRuns(this.current);
  }

  restore(snapshot: readonly KcBarRun[]): void {
    this.current = normalise(snapshot);
  }
}
