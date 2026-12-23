// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { KcShellRoleName } from '../../core';

export interface KcSectionEntry {
  readonly role: KcShellRoleName;
  readonly name: string;
  readonly own: boolean;
  readonly silent: boolean;
}
