// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { RecognitionModel, SpeechEngine } from './speech.constants';
import { kcSpeechStepReference, kcSpeechStepRequest } from './speech-window-step.helper';
import { UpdateSpeechSettingsRequest } from './update-speech-settings-request.interface';

describe('speech window step reference', () => {
  const changes: readonly UpdateSpeechSettingsRequest[] = [
    { engine: SpeechEngine.LOCAL_STT },
    { engine: SpeechEngine.NONE, pauseMs: 700 },
    { engine: SpeechEngine.LOCAL_STT, aiCorrection: true },
    { engine: SpeechEngine.LOCAL_STT, cleanup: false },
    { engine: SpeechEngine.NONE, replyVoice: 'supertonic:F4' },
    { engine: SpeechEngine.LOCAL_STT, recognitionModel: RecognitionModel.CLOUD_OPENAI },
  ];

  it.each(changes)('carries %o to the window and back', (change) => {
    const reference = kcSpeechStepReference(change);

    expect(reference).toMatch(/^[A-Za-z0-9_-]{1,128}$/);
    expect(kcSpeechStepRequest(reference, change.engine)).toEqual(change);
  });

  it.each(['', 'engine-other', 'pause-x', 'cleanup-maybe', 'model-LocalStt-eA', 'voice-', 'voice-eA'])('reads nothing out of "%s"', (reference) => {
    expect(kcSpeechStepRequest(reference, SpeechEngine.LOCAL_STT)).toBeNull();
  });
});
