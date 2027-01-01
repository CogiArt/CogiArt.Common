// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { AboutMeChoice } from './kc-about-me-choice.interface';
import { AboutMeTab } from './kc-about-me-tab.type';

export interface AboutMeLook {
  readonly key: string;
  readonly tab: AboutMeTab;
  readonly labelKey: string;
  readonly control: 'choice' | 'text' | 'area';
  readonly choices?: readonly AboutMeChoice[];
  readonly groupKey?: string;
}
