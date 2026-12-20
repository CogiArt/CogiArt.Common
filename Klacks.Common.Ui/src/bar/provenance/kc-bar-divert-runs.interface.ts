// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { KcBarRun } from './kc-bar-run.interface';

export interface KcBarDivertRuns {
  readonly beforeRuns: readonly KcBarRun[];
  readonly afterRuns: readonly KcBarRun[];
}
