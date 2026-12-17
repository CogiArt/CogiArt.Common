// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Makes the name of a microphone that may be kept in the browser next to its id, so the app can name a chosen microphone
 * while it is unplugged: the name trimmed, printable characters and blanks only (no control or format characters), at
 * most 200 characters. Anything else, also an empty name, gives null.
 * @param value - A microphone name as the browser gave it, or what the store returned
 */
import { AudioDeviceLabel } from './audio-device-label.type';

const AUDIO_DEVICE_LABEL_MAX_LENGTH = 200;
const PRINTABLE_PATTERN = /^[^\p{C}]+$/u;

export function toAudioDeviceLabel(value: string | null): AudioDeviceLabel | null {
  const trimmed = value?.trim() ?? '';
  return trimmed.length <= AUDIO_DEVICE_LABEL_MAX_LENGTH && PRINTABLE_PATTERN.test(trimmed) ? (trimmed as AudioDeviceLabel) : null;
}
