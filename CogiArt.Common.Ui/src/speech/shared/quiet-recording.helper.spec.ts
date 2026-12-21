// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { liftQuiet } from './quiet-recording.helper';

const tone = (amplitude: number, length = 16000): Float32Array<ArrayBuffer> =>
  Float32Array.from({ length }, (_, index) => amplitude * Math.sin((2 * Math.PI * 200 * index) / 16000));
const peakOf = (samples: Float32Array): number => samples.reduce((peak, sample) => Math.max(peak, Math.abs(sample)), 0);

describe('liftQuiet', () => {
  it('raises a very quiet recording to a level that can be heard, and says that the microphone is quiet', () => {
    const result = liftQuiet(tone(0.01));

    expect(peakOf(result.samples)).toBeCloseTo(0.35, 2);
    expect(result.quiet).toBe(true);
  });

  it('raises a soft recording without calling the microphone quiet', () => {
    const result = liftQuiet(tone(0.06));

    expect(peakOf(result.samples)).toBeCloseTo(0.35, 2);
    expect(result.quiet).toBe(false);
  });

  it('returns a normal recording unchanged', () => {
    const samples = tone(0.3);

    expect(liftQuiet(samples)).toEqual({ samples, quiet: false });
    expect(liftQuiet(samples).samples).toBe(samples);
  });

  it('does not raise the noise of a recording without a voice, but calls the microphone quiet', () => {
    const samples = tone(0.003);

    expect(liftQuiet(samples).samples).toBe(samples);
    expect(liftQuiet(samples).quiet).toBe(true);
    expect(liftQuiet(new Float32Array(0)).quiet).toBe(true);
  });

  it('is not misled by a single loud click, which is cut at full scale', () => {
    const samples = tone(0.01);
    samples.fill(0.9, 100, 130);

    const result = liftQuiet(samples);

    expect(peakOf(result.samples)).toBe(1);
    expect(peakOf(result.samples.subarray(200))).toBeCloseTo(0.35, 2);
  });
});
