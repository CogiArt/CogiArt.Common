// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { KcShellNavItem, KcShellRoleName } from '../../core';

export interface KcHouseFront {
  readonly role: KcShellRoleName | (string & {}) | null;
  readonly page: 'settings' | 'profile';
  readonly items: readonly KcShellNavItem[];
  /** The front app's settings sections: the second group of the settings page. */
  readonly sections: readonly KcShellNavItem[];
}
