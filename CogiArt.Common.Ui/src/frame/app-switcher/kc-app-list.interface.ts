// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { KcAppEntry } from './kc-app-entry.interface';

export interface KcAppList {
  readonly entries: readonly KcAppEntry[];
  /** The frame around the apps; null where there is none. */
  readonly frame: string | null;
}
