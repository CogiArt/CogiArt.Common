// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { RoleToken } from './role-token.interface';

export interface RoleOpening {
  readonly tokens: readonly RoleToken[];
  readonly question: boolean;
}
