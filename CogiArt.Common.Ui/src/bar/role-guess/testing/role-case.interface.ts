// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { RoleCaseRun } from './role-case-run.interface';

export interface RoleCase {
  readonly id: string;
  readonly language: string;
  readonly category: string;
  readonly runs: readonly RoleCaseRun[];
  readonly current: string;
  readonly locked: boolean;
  readonly available: readonly string[];
  readonly expected: string;
}
