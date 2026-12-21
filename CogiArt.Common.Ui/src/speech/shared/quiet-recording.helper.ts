// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Makes a quiet recording loud enough to be heard. The level of a recording is the loudness that only its loudest few samples
 * exceed, so a single click does not decide. A recording below the lift level is raised to the target level and cut at full
 * scale; a normal one is returned unchanged, and so is one that holds next to nothing, because only noise would be raised.
 * quiet says that the microphone is so quiet that the owner should hear about it, also when nothing was raised.
 * @param samples - Mono samples between -1 and 1
 */
import { RecordingLift } from './speech.constants';
import { LiftedSamples } from './lifted-samples.interface';

export function liftQuiet(samples: Float32Array<ArrayBuffer>): LiftedSamples {
  const level = levelOf(samples);
  const quiet = level < RecordingLift.QUIET_LEVEL;
  if (level < RecordingLift.MIN_LEVEL || level >= RecordingLift.LIFT_BELOW_LEVEL) return { samples, quiet };
  const gain = RecordingLift.TARGET_LEVEL / level;
  return { samples: samples.map((sample) => Math.min(1, Math.max(-1, sample * gain))), quiet };
}

function levelOf(samples: Float32Array): number {
  if (samples.length === 0) return 0;
  const sorted = samples.map((sample) => Math.abs(sample)).sort();
  return sorted[Math.floor((sorted.length - 1) * RecordingLift.LEVEL_QUANTILE)];
}
