// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { toAudioDeviceLabel } from './audio-device-label.helper';

describe('toAudioDeviceLabel', () => {
  it.each(['LH-97D LED', 'Mikrofonarray (Intel® Smart Sound Technologie)', 'Headset (Ärger-frei) «USB»'])('accepts the printable name %j', (value) => {
    expect(toAudioDeviceLabel(value)).toBe(value);
  });

  it('trims the name', () => {
    expect(toAudioDeviceLabel('  LH-97D LED  ')).toBe('LH-97D LED');
  });

  it.each([null, '', '   ', 'tab\there', 'new\nline', 'bell\u0007', 'hidden​join', 'x'.repeat(201)])('refuses %j', (value) => {
    expect(toAudioDeviceLabel(value)).toBeNull();
  });

  it('accepts the longest name', () => {
    expect(toAudioDeviceLabel('x'.repeat(200))).not.toBeNull();
  });
});
