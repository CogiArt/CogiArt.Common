// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The texts of a microphone that cannot be heard. mutedMicrophoneMessage says that the microphone delivers no sound and where
 * the mute may be switched (the app cannot switch it itself). missingMicrophoneMessage says that the chosen microphone is not
 * connected and that the app takes the system default until it is back, named when its name is known; with defaultMuted it
 * says both facts at once: the chosen microphone is missing and the system default is muted.
 * @param label - The kept name of the chosen microphone; null or empty when it is unknown
 * @param defaultMuted - The system default that the app took instead is muted
 */
import { MicrophoneDeviceKeys, MicrophoneRecordKeys } from './microphone-test-keys.constants';
import { MicrophoneMessage } from './microphone-message.interface';

const NO_PARAMS: Readonly<Record<string, string>> = {};

export function mutedMicrophoneMessage(): MicrophoneMessage {
  return { key: MicrophoneRecordKeys.MUTED, params: NO_PARAMS };
}

export function missingMicrophoneMessage(label: string | null, defaultMuted: boolean): MicrophoneMessage {
  const named = label !== null && label !== '';
  if (defaultMuted) {
    return named ? { key: MicrophoneDeviceKeys.MISSING_MUTED, params: { name: label } } : { key: MicrophoneDeviceKeys.MISSING_MUTED_UNNAMED, params: NO_PARAMS };
  }
  return named ? { key: MicrophoneDeviceKeys.MISSING, params: { name: label } } : { key: MicrophoneDeviceKeys.MISSING_UNNAMED, params: NO_PARAMS };
}
