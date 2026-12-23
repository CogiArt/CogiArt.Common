// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { RecognitionModelId } from './recognition-model.type';
import { SpeechEngineName } from './speech-engine.type';

export interface UpdateSpeechSettingsRequest {
  readonly engine: SpeechEngineName;
  readonly spokenReplies?: boolean;
  readonly replyVoice?: string;
  readonly aiCorrection?: boolean;
  readonly cleanup?: boolean;
  readonly recognitionModel?: RecognitionModelId;
  readonly pauseMs?: number;
  readonly recognitionHost?: string;
}
