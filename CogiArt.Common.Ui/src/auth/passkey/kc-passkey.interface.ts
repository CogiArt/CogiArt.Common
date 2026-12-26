// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface KcPasskey {
  readonly id: string;
  readonly name: string;
  readonly createdUtc: string;
  readonly lastUsedUtc: string | null;
}
