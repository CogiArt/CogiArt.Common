// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { RecognitionModelId } from './recognition-model.type';
import { SpeechCloudModelHost } from './speech-cloud-model-host.interface';
import { SpeechCloudQuestion } from './speech-cloud-question.interface';
import { SpeechCleanupServiceStateName } from './speech-cleanup-service-state.type';
import { SpeechEngineName } from './speech-engine.type';

export interface SpeechSettings {
  readonly engine: SpeechEngineName;
  readonly spokenReplies: boolean;
  readonly replyVoice: string;
  readonly aiCorrection: boolean;
  readonly cleanup: boolean;
  readonly cleanupService: SpeechCleanupServiceStateName;
  readonly cleanupOftenSlow: boolean;
  readonly recognitionModel: RecognitionModelId;
  readonly usableCloudModels: readonly RecognitionModelId[];
  readonly localModelsAvailable?: boolean;
  readonly postProcessMerged?: boolean;
  readonly pauseMs?: number | null;
  readonly managed?: boolean;
  readonly localServiceMissing?: boolean;
  /** The app only holds the settings; it neither recognises speech nor reads aloud. */
  readonly settingsOnly?: boolean;
  readonly cloudQuestions?: readonly SpeechCloudQuestion[];
  readonly cloudAgreed?: readonly SpeechCloudQuestion[];
  /** Given where choosing a cloud model is an agreement; a choice then carries the host. */
  readonly cloudModelHosts?: readonly SpeechCloudModelHost[];
  /** Given instead where choosing is no agreement; only for naming the machine, never sent back. */
  readonly cloudModelRecipients?: readonly SpeechCloudModelHost[];
}
