// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { SpeechHeard } from '../shared/speech-heard.type';

/** One spoken piece of SpeechPlaybackQueueService: its decoded sound, null while it is being decoded, and who is told how it ended. */
export interface SpeechPiece {
  readonly done: ((heard: SpeechHeard) => void) | undefined;
  buffer: AudioBuffer | null;
}
