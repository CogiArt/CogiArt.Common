// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { OwnerNotice } from './owner-notice.interface';

/** What the owner has not seen yet: the newest notices, how many older ones are open besides and the time of the oldest. */
export interface OwnerNotices {
  readonly notices: readonly OwnerNotice[];
  readonly further: number;
  readonly oldestUtc: string | null;
}
