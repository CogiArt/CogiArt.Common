// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { KcBarRoleName } from '../kc-bar-role.type';

export interface KcRoleState {
  /** Role in front. */
  readonly current: KcBarRoleName;
  /** Something is open in this role (draft, card, running answer, attached file). */
  readonly locked: boolean;
  /** Role the person chose by click for the present text, otherwise null. */
  readonly manual: KcBarRoleName | null;
  /** True at Enter; false while typing, when an unfinished typed word is not read yet. */
  readonly atSend: boolean;
}
