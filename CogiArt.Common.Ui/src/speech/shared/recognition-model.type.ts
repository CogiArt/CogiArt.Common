// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { RecognitionModel } from './speech.constants';

export type RecognitionModelId = (typeof RecognitionModel)[keyof typeof RecognitionModel];
