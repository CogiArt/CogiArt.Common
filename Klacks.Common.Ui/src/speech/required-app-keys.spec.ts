// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { missingRequiredAppKeys } from '../core';
import { TEST_APP_CATALOGUES } from '../testing/kc-translation.testing';
import { SPEECH_REQUIRED_APP_KEYS } from './required-app-keys.constants';

describe('SPEECH_REQUIRED_APP_KEYS', () => {
  it('missingAppKeys_lists_the_ten_speech_keys_for_an_empty_app_file', () => {
    expect(missingRequiredAppKeys({}, SPEECH_REQUIRED_APP_KEYS)).toEqual([
      'settings.speech.privacy',
      'settings.speech.cleanup.not-configured',
      'settings.speech.glossary.intro',
      'settings.speech.glossary.mishearings-hint',
      'settings.speech.microphone.hint',
      'speech.status.unreachable',
      'settings.speech.voice-privacy',
      'settings.speech.voice-replies-hint',
      'settings.speech.voice-unreachable',
      'speech.voice-error.voice-not-installed',
    ]);
    expect(missingRequiredAppKeys({ 'speech.status.unreachable': ' ' }, SPEECH_REQUIRED_APP_KEYS)).toHaveLength(10);
  });

  it.each(Object.keys(TEST_APP_CATALOGUES))('lists nothing for a file that brings every text (%s)', (language) => {
    expect(missingRequiredAppKeys(TEST_APP_CATALOGUES[language], SPEECH_REQUIRED_APP_KEYS)).toEqual([]);
  });
});
