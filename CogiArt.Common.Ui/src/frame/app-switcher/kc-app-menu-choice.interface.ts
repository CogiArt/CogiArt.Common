// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { KcAppSwitcherItem } from './kc-app-switcher-item.interface';

export interface KcAppMenuChoice {
  readonly item: KcAppSwitcherItem;
  readonly event: MouseEvent;
}
