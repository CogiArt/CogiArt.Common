// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { SpeechMissingModelStateName, SpeechModelFailureName } from './speech-missing-model.type';

/** A model the speech service does not have: what the owner is asked to agree to download. */
export interface SpeechMissingModel {
  readonly id: string;
  readonly sizeBytes: number;
  readonly source: string;
  readonly licence: string;
  readonly state: SpeechMissingModelStateName;
  readonly failure: SpeechModelFailureName | null;
}
