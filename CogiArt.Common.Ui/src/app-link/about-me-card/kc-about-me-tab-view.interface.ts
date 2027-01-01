// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { AboutMeGroup } from './kc-about-me-group.interface';
import { AboutMeTabMark } from './kc-about-me-tab-mark.type';
import { AboutMeTab } from './kc-about-me-tab.type';

export interface AboutMeTabView {
  readonly id: AboutMeTab;
  readonly labelKey: string;
  readonly mark: AboutMeTabMark | null;
  readonly groups: readonly AboutMeGroup[];
}
