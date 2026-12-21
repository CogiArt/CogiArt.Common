// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The constraints of a microphone request: audio only, with echo cancellation and noise suppression (wishes, a browser
 * without them still opens the microphone), with automatic gain for a recording, because many microphones are too quiet for the
 * speech recognition without it, and without it while the microphone listens over a spoken reply, because the gain would also
 * raise what is left of the reply, and voice isolation where the browser offers it (an advanced wish, ignored
 * elsewhere), with the chosen microphone when there is one (exact, so a missing microphone fails with OverconstrainedError
 * instead of silently using another one), else the system default. Echo cancellation keeps a spoken reply out of the
 * recording. stopTracks ends every track of a stream, which switches the microphone off.
 * @param deviceId - The id of the chosen microphone; null for the system default
 * @param automaticGain - Whether the browser raises a quiet voice
 * @param stream - The stream to end
 */
import { VoiceIsolationConstraintSet } from './voice-isolation-constraint-set.interface';

const VOICE_ISOLATION: VoiceIsolationConstraintSet = { voiceIsolation: true };

export function audioConstraints(deviceId: string | null, automaticGain: boolean): MediaStreamConstraints {
  const voice: MediaTrackConstraints = { echoCancellation: true, noiseSuppression: true, autoGainControl: automaticGain, advanced: [VOICE_ISOLATION] };
  return { audio: deviceId === null ? voice : { ...voice, deviceId: { exact: deviceId } } };
}

export function stopTracks(stream: MediaStream): void {
  stream.getTracks().forEach((track) => track.stop());
}
