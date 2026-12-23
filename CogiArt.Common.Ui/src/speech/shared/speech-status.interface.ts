// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { SpeechEngineName } from './speech-engine.type';
import { SpeechModelInstallStateName } from './speech-model-install-state.type';
import { SpeechReasonName } from './speech-reason.type';

export interface SpeechStatus {
  readonly engine: SpeechEngineName;
  readonly ready: boolean;
  readonly reason: SpeechReasonName | null;
  readonly chosenModel: SpeechModelInstallStateName;
  readonly pauseMs?: number | null;
  /** A shared cloud service waits for the owner's agreement. */
  readonly cloudConsentNeeded?: boolean;
}
