// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { AboutMeBlock } from './kc-about-me-block.interface';

export interface AboutMeGroup {
  readonly id: string;
  readonly titleKey: string | null;
  readonly blocks: readonly AboutMeBlock[];
}
