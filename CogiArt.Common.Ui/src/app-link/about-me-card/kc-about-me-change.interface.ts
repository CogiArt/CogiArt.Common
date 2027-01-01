// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { AboutMeEntry } from '../shared/about-me-entry.interface';

export interface AboutMeChange {
  readonly slot: string;
  readonly entry: AboutMeEntry;
  /** The value is a suggestion the person has not typed over. */
  readonly suggested: boolean;
}
