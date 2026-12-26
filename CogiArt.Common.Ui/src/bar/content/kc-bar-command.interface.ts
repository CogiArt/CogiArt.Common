// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface KcBarCommand {
  readonly kind: 'button' | 'remove';
  readonly key: string;
}
