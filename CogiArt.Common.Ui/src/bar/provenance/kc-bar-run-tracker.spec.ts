// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { KC_BAR_ORIGIN_TRUST } from './kc-bar-origin-trust.constants';
import { KcBarOrigin } from './kc-bar-origin.constants';
import { KcBarOrigin as KcBarOriginType } from './kc-bar-origin.type';
import { KcBarRunTracker } from './kc-bar-run-tracker';

const TYPED = KcBarOrigin.TYPED;
const DICTATED = KcBarOrigin.DICTATED;
const FOREIGN = KcBarOrigin.FOREIGN;

function trackerWith(text: string, origin: KcBarOriginType = DICTATED): KcBarRunTracker {
  const tracker = new KcBarRunTracker();
  tracker.reset(text, origin);
  return tracker;
}

function summary(tracker: KcBarRunTracker): string[] {
  return tracker.runs().map((run) => `${run.origin}:${run.text}`);
}

describe('KcBarRunTracker', () => {
  it('starts empty', () => {
    const tracker = new KcBarRunTracker();
    expect(tracker.text()).toBe('');
    expect(tracker.runs()).toEqual([]);
  });

  it('reset with text gives one run, reset with empty text gives none', () => {
    const tracker = trackerWith('hello', DICTATED);
    expect(summary(tracker)).toEqual(['Dictated:hello']);
    tracker.reset('', TYPED);
    expect(tracker.runs()).toEqual([]);
    expect(tracker.text()).toBe('');
  });

  it('insert at the end gives two runs', () => {
    const tracker = trackerWith('hello', DICTATED);
    tracker.replace(5, 5, ' there', TYPED);
    expect(summary(tracker)).toEqual(['Dictated:hello', 'Typed: there']);
  });

  it('insert at the start gives two runs', () => {
    const tracker = trackerWith('hello', DICTATED);
    tracker.replace(0, 0, 'oh ', TYPED);
    expect(summary(tracker)).toEqual(['Typed:oh ', 'Dictated:hello']);
  });

  it('typed text inside a Dictated run splits it into Dictated, Typed, Dictated', () => {
    const tracker = trackerWith('abcdef');
    tracker.replace(3, 3, 'XY', TYPED);
    expect(summary(tracker)).toEqual(['Dictated:abc', 'Typed:XY', 'Dictated:def']);
    expect(tracker.text()).toBe('abcXYdef');
  });

  it('keeps the origin of the part after the insertion', () => {
    const tracker = trackerWith('abcdef', FOREIGN);
    tracker.replace(3, 3, 'XY', TYPED);
    expect(tracker.runs()[2]).toEqual({ origin: FOREIGN, text: 'def' });
  });

  it('a deletion over two runs shrinks both', () => {
    const tracker = trackerWith('abcd', DICTATED);
    tracker.replace(4, 4, 'efgh', TYPED);
    tracker.replace(2, 6, '', TYPED);
    expect(summary(tracker)).toEqual(['Dictated:ab', 'Typed:gh']);
  });

  it('a deletion drops an emptied run and merges the neighbours of the same origin', () => {
    const tracker = trackerWith('ab', DICTATED);
    tracker.replace(2, 2, 'cd', TYPED);
    tracker.replace(4, 4, 'ef', DICTATED);
    tracker.replace(2, 4, '', TYPED);
    expect(summary(tracker)).toEqual(['Dictated:abef']);
  });

  it('a deletion of everything leaves no runs', () => {
    const tracker = trackerWith('abc');
    tracker.replace(0, 3, '', TYPED);
    expect(tracker.runs()).toEqual([]);
    expect(tracker.text()).toBe('');
  });

  it('replacing a selection that spans runs', () => {
    const tracker = trackerWith('abcd', FOREIGN);
    tracker.replace(4, 4, 'efgh', DICTATED);
    tracker.replace(2, 6, 'XY', TYPED);
    expect(summary(tracker)).toEqual(['Foreign:ab', 'Typed:XY', 'Dictated:gh']);
    expect(tracker.text()).toBe('abXYgh');
  });

  it('inserting nothing and deleting nothing change nothing', () => {
    const tracker = trackerWith('abcd', DICTATED);
    tracker.replace(4, 4, 'ef', TYPED);
    const before = summary(tracker);
    tracker.replace(2, 2, '', TYPED);
    tracker.replace(0, 0, '', FOREIGN);
    tracker.replace(6, 6, '', FOREIGN);
    expect(summary(tracker)).toEqual(before);
  });

  it('adjacent equal origins merge', () => {
    const tracker = trackerWith('ab', TYPED);
    tracker.replace(2, 2, 'cd', TYPED);
    tracker.replace(0, 0, 'zz', TYPED);
    expect(summary(tracker)).toEqual(['Typed:zzabcd']);
  });

  it('inserting the same origin inside a run keeps one run', () => {
    const tracker = trackerWith('abcd', DICTATED);
    tracker.replace(2, 2, 'XX', DICTATED);
    expect(summary(tracker)).toEqual(['Dictated:abXXcd']);
  });

  it('clamps out-of-range positions', () => {
    const tracker = trackerWith('abc', DICTATED);
    tracker.replace(99, 120, 'd', TYPED);
    tracker.replace(-5, -1, 'z', FOREIGN);
    expect(summary(tracker)).toEqual(['Foreign:z', 'Dictated:abc', 'Typed:d']);
  });

  it('clamps a range reaching beyond both ends', () => {
    const tracker = trackerWith('abc', DICTATED);
    tracker.replace(-4, 50, 'q', TYPED);
    expect(summary(tracker)).toEqual(['Typed:q']);
  });

  it('swaps a reversed range', () => {
    const tracker = trackerWith('abcdef', DICTATED);
    tracker.replace(4, 2, 'X', TYPED);
    expect(summary(tracker)).toEqual(['Dictated:ab', 'Typed:X', 'Dictated:ef']);
  });

  it('treats non-integer or NaN positions defensively', () => {
    const tracker = trackerWith('abc', DICTATED);
    tracker.replace(Number.NaN, Number.NaN, 'x', TYPED);
    expect(tracker.text().length).toBe(4);
    expect(tracker.text().includes('x')).toBe(true);
  });

  it('restore returns exactly the earlier runs', () => {
    const tracker = trackerWith('abcd', DICTATED);
    tracker.replace(2, 2, 'XY', TYPED);
    const snapshot = tracker.snapshot();
    const expected = summary(tracker);
    tracker.replace(0, 8, 'other', FOREIGN);
    tracker.restore(snapshot);
    expect(summary(tracker)).toEqual(expected);
    expect(tracker.text()).toBe('abXYcd');
  });

  it('a later change does not alter an earlier snapshot', () => {
    const tracker = trackerWith('abcd', DICTATED);
    const snapshot = tracker.snapshot();
    tracker.replace(4, 4, 'ef', TYPED);
    tracker.replace(0, 1, '', TYPED);
    expect(snapshot).toEqual([{ origin: DICTATED, text: 'abcd' }]);
  });

  it('changing the tracker after restore does not alter the restored snapshot', () => {
    const tracker = trackerWith('abcd', DICTATED);
    const snapshot = tracker.snapshot();
    tracker.restore(snapshot);
    tracker.replace(4, 4, 'ef', TYPED);
    expect(snapshot).toEqual([{ origin: DICTATED, text: 'abcd' }]);
  });

  it('the returned runs are not a live view', () => {
    const tracker = trackerWith('ab', DICTATED);
    const runs = tracker.runs();
    tracker.replace(2, 2, 'c', TYPED);
    expect(runs).toEqual([{ origin: DICTATED, text: 'ab' }]);
  });

  it('text always equals the concatenation of the run texts, never with an empty run', () => {
    const tracker = trackerWith('hello world', DICTATED);
    const origins = [TYPED, DICTATED, FOREIGN];
    const steps: [number, number, string][] = [
      [5, 5, ' big'],
      [0, 3, ''],
      [2, 9, 'XYZ'],
      [100, 100, 'end'],
      [3, 3, ''],
      [1, 4, 'q'],
      [0, 1000, 'fresh'],
    ];
    steps.forEach(([start, end, inserted], index) => {
      tracker.replace(start, end, inserted, origins[index % origins.length]);
      expect(tracker.text()).toBe(tracker.runs().map((run) => run.text).join(''));
      expect(tracker.runs().every((run) => run.text.length > 0)).toBe(true);
      const runs = tracker.runs();
      for (let i = 1; i < runs.length; i++) {
        expect(runs[i].origin).not.toBe(runs[i - 1].origin);
      }
    });
  });
});

describe('KcBarRunTracker and heard text', () => {
  it.each([
    [KcBarOrigin.HEARD, KcBarOrigin.DICTATED],
    [KcBarOrigin.DICTATED, KcBarOrigin.HEARD],
  ])('keeps the heard text when a deletion between %s and %s is ambiguous', (first, second) => {
    const tracker = trackerWith('a', first);
    tracker.replace(1, 1, 'a', second);

    tracker.replaceByComparison('a', FOREIGN);

    expect(summary(tracker)).toEqual(['Heard:a']);
  });

  it('ranks it between foreign and dictated text and leaves the weight of the others to each other as it was', () => {
    const trust = KC_BAR_ORIGIN_TRUST;

    expect(trust.Foreign).toBe(0);
    expect(trust.Heard).toBeGreaterThan(trust.Foreign);
    expect(trust.Heard).toBeLessThan(trust.Dictated);
    expect(trust.Typed).toBe(2 * trust.Dictated);
  });
});

describe('KcBarRunTracker and surrogate pairs', () => {
  it('keeps a replaced character whole in one run', () => {
    const tracker = new KcBarRunTracker();
    tracker.reset('a\u{1F600}', KcBarOrigin.TYPED);

    tracker.replaceByComparison('a\u{1F601}', KcBarOrigin.FOREIGN);

    expect(tracker.runs()).toEqual([
      { origin: KcBarOrigin.TYPED, text: 'a' },
      { origin: KcBarOrigin.FOREIGN, text: '\u{1F601}' },
    ]);
  });

  it('does not split a character when a deletion is ambiguous', () => {
    const tracker = new KcBarRunTracker();
    tracker.reset('\u{1F600}', KcBarOrigin.FOREIGN);
    tracker.replace(2, 2, '\u{1F600}', KcBarOrigin.TYPED);

    tracker.replaceByComparison('\u{1F600}', KcBarOrigin.FOREIGN);

    expect(tracker.runs().every((run) => run.text === '\u{1F600}')).toBe(true);
  });
});
