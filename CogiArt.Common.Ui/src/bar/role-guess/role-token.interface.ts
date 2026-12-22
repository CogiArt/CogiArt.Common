// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface RoleToken {
  /** Lower-case word without accents. */
  readonly word: string;
  /** Characters between this word and the next one. */
  readonly after: string;
}
