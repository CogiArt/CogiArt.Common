// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Level of a block of audio for the level meter. rmsOf is the root mean square of the samples (0 for an empty block);
 * litBarCount turns it into the number of lit bars of the meter in even steps of decibels, as the ear hears it, so a quiet
 * microphone shows something too: no bar at the floor or below, all bars at the full level or above.
 * @param samples - Mono samples between -1 and 1
 * @param rms - Root mean square of a block
 * @param barCount - Number of bars of the meter
 */
import { SpeechLimits } from './speech.constants';

const DECIBELS_PER_DECADE = 20;

export function rmsOf(samples: Float32Array): number {
  if (samples.length === 0) return 0;
  let sum = 0;
  for (const sample of samples) sum += sample * sample;
  return Math.sqrt(sum / samples.length);
}

export function litBarCount(rms: number, barCount: number): number {
  if (rms <= 0) return 0;
  const decibels = DECIBELS_PER_DECADE * Math.log10(rms);
  const part = (decibels - SpeechLimits.LEVEL_FLOOR_DB) / (SpeechLimits.LEVEL_FULL_DB - SpeechLimits.LEVEL_FLOOR_DB);
  return Math.round(Math.min(1, Math.max(0, part)) * barCount);
}
