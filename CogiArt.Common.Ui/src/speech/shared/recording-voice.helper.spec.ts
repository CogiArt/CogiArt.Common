// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { bargeInConfirmed, pauseEndsRecording } from './voice-activity.helper';
import { nextRecordingVoice, RECORDING_VOICE_START, voiceAfterInterruption } from './recording-voice.helper';

const BLOCK_MS = 128;
const PAUSE_MS = 1000;
const MEASURED_SILENCE = [
  7e-5, 7.8e-5, 8.8e-5, 5.8e-5, 1.9e-5, 3e-5, 7.4e-5, 2.4e-5, 2.3e-5, 0.0012, 0.00029, 9.5e-5, 3.4e-5, 3.7e-5, 6.3e-5, 3.2e-5, 1.8e-5, 2.1e-5, 0.00013,
];
const MEASURED_SPEECH = [
  0.012, 0.028, 0.023, 0.007, 0.0036, 0.0013, 0.0016, 0.0077, 0.0082, 0.014, 0.0088, 0.0058, 0.006, 0.0071, 0.0054, 0.0048, 0.0044, 0.0054, 0.0009, 0.00068,
  0.0083, 0.0073, 0.0057, 0.0043, 0.00068, 0.00026, 0.0039, 0.0027,
];
const MEASURED_END = [0.00028, 0.00015, 8.4e-5, 4.2e-5, 1.9e-5, 5.6e-5, 2.8e-5, 1.6e-5, 1.7e-5, 4.6e-5, 2.7e-5];
const HALF_KNOB = 0.25;

/** Index of the block at which a recording would end by itself, or -1. */
function endOf(levels: readonly number[], start = RECORDING_VOICE_START): number {
  let state = start;
  return levels.findIndex((rms) => {
    state = nextRecordingVoice(state, rms, BLOCK_MS);
    return pauseEndsRecording(state.activity, PAUSE_MS);
  });
}

const heardIn = (levels: readonly number[]): boolean =>
  levels.reduce((state, rms) => nextRecordingVoice(state, rms, BLOCK_MS), RECORDING_VOICE_START).activity.heard;

describe('recording voice', () => {
  it.each([1, HALF_KNOB])('ends a measured recording of a quiet desk microphone only after the last word (level x %s)', (factor) => {
    const spoken = [...MEASURED_SILENCE, ...MEASURED_SPEECH];
    const levels = [...spoken, ...MEASURED_END].map((rms) => rms * factor);

    expect(endOf(levels)).toBeGreaterThanOrEqual(spoken.length);
  });

  it('hears nothing in the silence of that microphone, also with the click that started the recording', () => {
    expect(heardIn(MEASURED_SILENCE)).toBe(false);
    expect(heardIn([...MEASURED_END, 0.006, ...MEASURED_END])).toBe(false);
  });

  it('starts speech at the first words, when nobody was silent before', () => {
    expect(endOf([0.05, 0.06, 0.04, 0.05, ...new Array<number>(8).fill(0.001)])).toBe(11);
  });

  it('keeps the fixed level for a normal voice in a noisy room, so the noise still counts as a pause', () => {
    const noise = new Array<number>(12).fill(0.003);

    expect(heardIn(noise)).toBe(false);
    expect(endOf([...noise, 0.1, 0.12, 0.1, ...noise])).toBe(22);
  });

  it('still ends in an office with some noise when a soft voice speaks into a normal microphone', () => {
    const office = new Array<number>(8).fill(0.002);

    expect(endOf([...office, 0.05, 0.04, 0.05, ...office])).toBe(18);
  });

  it('does not take a short breath in a quiet room for the first word', () => {
    const room = new Array<number>(10).fill(0.0003);

    expect(heardIn([...room, 0.006, 0.006, ...room])).toBe(false);
    expect(heardIn([...room, 0.006, 0.006, 0.006])).toBe(true);
  });

  it('does not take the silence of a starting microphone for a silent room', () => {
    expect(heardIn([0, 0.00001, ...new Array<number>(12).fill(0.004)])).toBe(false);
  });

  it('goes on with the fixed level after an interruption', () => {
    const activity = { heard: true, speechMs: 512, silentMs: 0 };

    expect(bargeInConfirmed(voiceAfterInterruption(activity).activity)).toBe(true);
    expect(endOf(new Array<number>(8).fill(0.003), voiceAfterInterruption(activity))).toBe(7);
  });
});
