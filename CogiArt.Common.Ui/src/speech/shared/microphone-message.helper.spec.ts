// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { MicrophoneDeviceKeys, MicrophoneRecordKeys } from './microphone-test-keys.constants';
import { missingMicrophoneMessage, mutedMicrophoneMessage } from './microphone-message.helper';

describe('microphone messages', () => {
  it('says that a muted microphone delivers no sound', () => {
    expect(mutedMicrophoneMessage()).toEqual({ key: MicrophoneRecordKeys.MUTED, params: {} });
  });

  it('names the missing microphone when its name is known', () => {
    expect(missingMicrophoneMessage('LH-97D LED', false)).toEqual({ key: MicrophoneDeviceKeys.MISSING, params: { name: 'LH-97D LED' } });
  });

  it.each([null, ''])('speaks of the chosen microphone in general words when the name is %j', (label) => {
    expect(missingMicrophoneMessage(label, false)).toEqual({ key: MicrophoneDeviceKeys.MISSING_UNNAMED, params: {} });
  });

  it('says both facts at once when the chosen microphone is missing and the system default is muted', () => {
    expect(missingMicrophoneMessage('LH-97D LED', true)).toEqual({ key: MicrophoneDeviceKeys.MISSING_MUTED, params: { name: 'LH-97D LED' } });
    expect(missingMicrophoneMessage(null, true)).toEqual({ key: MicrophoneDeviceKeys.MISSING_MUTED_UNNAMED, params: {} });
  });
});
