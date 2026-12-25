// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/** One local calendar day (yyyy-MM-dd) and how many things fell on it. */
export interface KcDayCount {
  readonly dayKey: string;
  readonly count: number;
}
