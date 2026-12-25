// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The translation keys of a day chart, which the app supplies: caption and the two column names of the table for screen readers, the
 * word for today, and the title of a bar with no, one or several things (parameters date and count).
 */
export interface KcDayChartKeys {
  readonly caption: string;
  readonly day: string;
  readonly count: string;
  readonly today: string;
  readonly none: string;
  readonly one: string;
  readonly many: string;
}
