// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { VoiceActivityState } from './voice-activity-state.interface';

export interface RecordingVoiceState {
  readonly activity: VoiceActivityState;
  readonly elapsedMs: number;
  readonly softMs: number;
  readonly previousRms: number;
  readonly noiseFloor: number;
  readonly loudestRms: number;
}
