// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface AboutMeLine {
  readonly slot: string;
  readonly domId: string;
  readonly id: string | null;
  readonly value: string;
  readonly label: string;
  /** The value is a suggestion that nothing has stored or typed yet. */
  readonly suggested: boolean;
}
