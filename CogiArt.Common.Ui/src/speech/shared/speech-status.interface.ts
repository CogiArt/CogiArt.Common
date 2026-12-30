// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { SpeechEngineName } from './speech-engine.type';
import { SpeechMissingModel } from './speech-missing-model.interface';
import { SpeechModelInstallStateName } from './speech-model-install-state.type';
import { SpeechReasonName } from './speech-reason.type';

export interface SpeechStatus {
  readonly engine: SpeechEngineName;
  readonly ready: boolean;
  readonly reason: SpeechReasonName | null;
  readonly chosenModel: SpeechModelInstallStateName;
  readonly pauseMs?: number | null;
  /** True: recordings are recognised by the app's own speech service. Missing with a cloud model and from an older API. */
  readonly localRecognition?: boolean;
  /** A shared cloud service waits for the owner's agreement. */
  readonly cloudConsentNeeded?: boolean;
  /** Needed models the speech service does not have. */
  readonly missingModels?: readonly SpeechMissingModel[];
}
