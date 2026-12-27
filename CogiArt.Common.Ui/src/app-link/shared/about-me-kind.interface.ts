// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { AboutMeRow } from './about-me-row.interface';

export interface AboutMeKind {
  readonly key: string;
  readonly multiple: boolean;
  readonly maxLength: number;
  readonly labelled: boolean;
  readonly everyApp: boolean;
  readonly recipients: readonly string[];
  readonly rows: readonly AboutMeRow[];
}
