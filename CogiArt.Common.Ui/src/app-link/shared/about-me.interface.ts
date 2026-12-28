// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { AboutMeKind } from './about-me-kind.interface';

export interface AboutMe {
  readonly kinds: readonly AboutMeKind[];
  readonly changedUtc?: string | null;
  readonly unlinked?: readonly string[];
}
