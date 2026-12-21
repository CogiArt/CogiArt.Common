// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Voice activity of a running recording that also works with a quiet microphone. Speech starts at a level well above the noise
 * of the room. Once it was heard, the level follows the loudest block of the recording, so a pause is measured against this
 * voice and not against a fixed loudness, but it stays well above the noise, so the room never counts as speech. The level is
 * never higher than the fixed one of a normal microphone nor lower than a minimum. Below the fixed level a voice has to last for a
 * moment before it counts, so a click or a short breath does not start speech. The noise is the quietest pair of neighbouring
 * blocks so far; the first moment of a recording does not count, because a microphone starts with silence.
 * voiceAfterInterruption is the state of a recording that began by speaking over a reply: speech counts as heard, and the
 * loudest block is set so high that the level stays the fixed one.
 * @param state - The state after the previous block; RECORDING_VOICE_START before the first one
 * @param rms - Root mean square of the block
 * @param blockMs - Length of the block in milliseconds
 * @param activity - The voice activity that interrupted the reply
 */
import { VoiceActivity } from './speech-input.constants';
import { RecordingVoiceState } from './recording-voice-state.interface';
import { VoiceActivityState } from './voice-activity-state.interface';
import { nextVoiceActivity, VOICE_ACTIVITY_START } from './voice-activity.helper';

export const RECORDING_VOICE_START: RecordingVoiceState = {
  activity: VOICE_ACTIVITY_START,
  elapsedMs: 0,
  softMs: 0,
  previousRms: 0,
  noiseFloor: Number.POSITIVE_INFINITY,
  loudestRms: 0,
};

export function nextRecordingVoice(state: RecordingVoiceState, rms: number, blockMs: number): RecordingVoiceState {
  const settled = state.elapsedMs >= VoiceActivity.SETTLE_MS;
  const noiseFloor = settled ? Math.min(state.noiseFloor, Math.max(state.previousRms, rms)) : state.noiseFloor;
  const loudestRms = Math.max(state.loudestRms, rms);
  const aboveNoise = noiseFloor * VoiceActivity.ONSET_ABOVE_NOISE_FACTOR;
  const threshold = limited(state.activity.heard ? Math.max(aboveNoise, loudestRms * VoiceActivity.ONSET_PART_OF_LOUDEST) : aboveNoise);
  const softMs = rms > threshold ? state.softMs + blockMs : 0;
  const counts = state.activity.heard || rms > VoiceActivity.ONSET_RMS || softMs >= VoiceActivity.SOFT_ONSET_MIN_MS;
  return {
    activity: nextVoiceActivity(state.activity, counts ? rms : 0, threshold, blockMs),
    elapsedMs: state.elapsedMs + blockMs,
    softMs,
    previousRms: settled ? rms : Number.POSITIVE_INFINITY,
    noiseFloor,
    loudestRms,
  };
}

function limited(threshold: number): number {
  return Math.min(VoiceActivity.ONSET_RMS, Math.max(VoiceActivity.MIN_ONSET_RMS, threshold));
}

export function voiceAfterInterruption(activity: VoiceActivityState): RecordingVoiceState {
  return { ...RECORDING_VOICE_START, activity, loudestRms: VoiceActivity.ONSET_RMS / VoiceActivity.ONSET_PART_OF_LOUDEST };
}
