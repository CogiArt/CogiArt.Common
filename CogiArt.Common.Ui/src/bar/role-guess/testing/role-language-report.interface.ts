// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { RoleMetric } from './role-metric.interface';

export interface RoleLanguageReport {
  readonly total: number;
  readonly wrongSwitch: RoleMetric;
  readonly missedSwitch: RoleMetric;
  readonly rightRole: RoleMetric;
  readonly forbiddenSwitch: readonly string[];
}
