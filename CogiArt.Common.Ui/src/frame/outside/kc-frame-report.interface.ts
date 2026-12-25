// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { KcFrameShell } from './kc-frame-shell.interface';
import { KC_FRAME_CONTRACT_VERSION } from './kc-frame-contract';

export interface KcFrameReport {
  readonly version: typeof KC_FRAME_CONTRACT_VERSION;
  readonly shell: KcFrameShell | null;
}
