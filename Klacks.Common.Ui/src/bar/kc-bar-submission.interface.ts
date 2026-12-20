// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { KcBarRun } from './provenance/kc-bar-run.interface';

export interface KcBarSubmission {
  readonly runs: readonly KcBarRun[];
  readonly text: string;
}
