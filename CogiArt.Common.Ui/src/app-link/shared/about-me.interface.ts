// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { AboutMeField } from './about-me-field.interface';

export interface AboutMe {
  readonly fields: readonly AboutMeField[];
  readonly changedUtc?: string | null;
}
