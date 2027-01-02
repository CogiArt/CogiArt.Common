// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { AboutMeRow } from './about-me-row.interface';

export interface AboutMeKind {
  readonly key: string;
  readonly multiple: boolean;
  readonly maxLength: number;
  readonly labelled: boolean;
  readonly recipients: readonly string[];
  /** The apps that get this kind only to replace it on the way to a cloud model; a house from before this says nothing. */
  readonly maskRecipients?: readonly string[];
  readonly rows: readonly AboutMeRow[];
}
