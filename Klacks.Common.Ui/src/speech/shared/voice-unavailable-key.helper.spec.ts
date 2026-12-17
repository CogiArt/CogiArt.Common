// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { voiceUnavailableKey } from './voice-unavailable-key.helper';

describe('voiceUnavailableKey', () => {
  it.each([
    ['NotConfigured', 'speech.voice-error.not-configured'],
    ['VoiceNotInstalled', 'speech.voice-error.voice-not-installed'],
    ['Unreachable', 'speech.voice-error.unreachable'],
    ['Refused', 'speech.voice-error.refused'],
    ['BadAnswer', 'speech.voice-error.bad-answer'],
    ['NoLocalService', 'speech.voice-error.no-local-service'],
    ['ModelsInstalling', null],
    ['ModelsInstallRetrying', null],
    ['constructor', null],
    [null, null],
    [undefined, null],
  ])('maps %s to %s', (reason, key) => {
    expect(voiceUnavailableKey(reason)).toBe(key);
  });
});
