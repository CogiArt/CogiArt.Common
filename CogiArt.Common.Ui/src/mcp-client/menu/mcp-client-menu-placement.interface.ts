// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface McpClientMenuPlacement {
  readonly horizontal: 'start' | 'end';
  readonly vertical: 'below' | 'above';
  readonly maxWidth: number | null;
}
