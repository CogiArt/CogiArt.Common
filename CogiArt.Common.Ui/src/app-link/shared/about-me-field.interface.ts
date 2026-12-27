// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface AboutMeField {
  readonly key: string;
  readonly maxLength: number;
  readonly value: string;
  readonly recipients: readonly string[];
}
