// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { recognitionModelHintKey } from './recognition-model-hint.helper';

describe('recognitionModelHintKey', () => {
  it.each([
    ['ribbon-1-int8', 'Installing', 'settings.speech.model-loading'],
    ['ribbon-1-int8', 'FailedWillRetry', 'settings.speech.model-retrying'],
    ['parakeet-tdt-0.6b-v3-int8', 'Installing', 'speech.models.installing'],
    ['parakeet-tdt-0.6b-v3-int8', 'FailedWillRetry', 'speech.models.retrying'],
    ['ribbon-1-int8', 'Ready', null],
    ['ribbon-1-int8', 'NotNeeded', null],
    ['ribbon-1-int8', null, null],
  ] as const)('%s in state %s gives %s', (chosen, state, key) => {
    expect(recognitionModelHintKey(chosen, state)).toBe(key);
  });
});
