// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface CreateMcpTokenRequest {
  readonly label: string;
  readonly scope?: string | null;
  readonly confirmed?: boolean;
}
