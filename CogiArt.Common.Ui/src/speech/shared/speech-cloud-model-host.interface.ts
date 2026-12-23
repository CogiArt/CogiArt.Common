// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { RecognitionModelId } from './recognition-model.type';

/** The host a recording of this cloud model would go to now; shown to the owner and sent back with the choice. */
export interface SpeechCloudModelHost {
  readonly model: RecognitionModelId;
  readonly host: string;
}
