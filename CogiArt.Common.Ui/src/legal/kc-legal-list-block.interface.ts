// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface KcLegalListBlock {
  readonly kind: 'list';
  readonly id?: string;
  readonly keys: readonly string[];
}
