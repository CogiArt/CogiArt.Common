// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { Signal } from '@angular/core';
import { SpeechInputController } from '../../speech/input/speech-input.controller';
import { KcBarRun } from '../provenance/kc-bar-run.interface';

export interface KcHandOverSource {
  readonly speech: Signal<SpeechInputController | null>;
  handOut(): readonly KcBarRun[];
  release(sent: readonly KcBarRun[]): void;
}
