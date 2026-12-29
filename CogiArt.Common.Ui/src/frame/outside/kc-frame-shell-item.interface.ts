// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface KcFrameShellItem {
  readonly id: string;
  readonly label: string;
  readonly path?: string;
  readonly href?: string;
  readonly symbol?: string;
  readonly count?: number;
}
