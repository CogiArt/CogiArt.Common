// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { SpeechCorrectionOutcome } from './speech.constants';

export type SpeechCorrection = (typeof SpeechCorrectionOutcome)[keyof typeof SpeechCorrectionOutcome];
