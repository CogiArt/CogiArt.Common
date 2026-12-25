// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { KcBarRoleName } from '../../bar/kc-bar-role.type';

/** One app the frame offers; how many there are is not fixed. */
export interface KcOuterApp {
  readonly id: string;
  readonly title: string;
  readonly role: KcBarRoleName;
}
