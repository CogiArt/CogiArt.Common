// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { SpeechMissingModelState, SpeechModelFailure } from './speech.constants';

export type SpeechMissingModelStateName = (typeof SpeechMissingModelState)[keyof typeof SpeechMissingModelState];

export type SpeechModelFailureName = (typeof SpeechModelFailure)[keyof typeof SpeechModelFailure];
