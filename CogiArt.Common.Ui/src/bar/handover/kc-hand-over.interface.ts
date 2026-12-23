// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { KcShellHandOverModeName } from '../../core';
import { KcBarRoleName } from '../kc-bar-role.type';
import { KcBarRun } from '../provenance/kc-bar-run.interface';

export interface KcHandOver {
  readonly id: string;
  readonly from: KcBarRoleName | null;
  readonly mode: KcShellHandOverModeName;
  readonly runs: readonly KcBarRun[];
  readonly text: string;
  readonly provenOnThisPc: boolean;
}
