// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface AppLinkDefaultQuestion {
  readonly modelId: string;
  readonly name: string;
  readonly ownName: string;
  readonly ownOff: boolean;
  readonly provider: string;
  readonly host: string;
}
