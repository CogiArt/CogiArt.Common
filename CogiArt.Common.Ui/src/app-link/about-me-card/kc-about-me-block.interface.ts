// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { AboutMeKind } from '../shared/about-me-kind.interface';
import { AboutMeLine } from './kc-about-me-line.interface';
import { AboutMeLook } from './kc-about-me-look.interface';

export interface AboutMeBlock extends AboutMeKind, AboutMeLook {
  readonly lines: readonly AboutMeLine[];
  /** Recipients without a connection noted for them. */
  readonly later: readonly string[];
}
