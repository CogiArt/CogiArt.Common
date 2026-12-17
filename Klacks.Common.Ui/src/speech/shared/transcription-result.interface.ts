// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { SpeechCorrection } from './speech-correction.type';

export interface TranscriptionResult {
  readonly text: string;
  readonly beforeCleanup?: string;
  readonly correction: SpeechCorrection;
}
