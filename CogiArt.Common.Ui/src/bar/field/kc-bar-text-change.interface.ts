// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { KcBarRun } from '../provenance/kc-bar-run.interface';

export interface KcBarTextChange {
  readonly text: string;
  readonly runs: readonly KcBarRun[];
}
