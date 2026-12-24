// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface KcHouseStart {
  readonly attemptId: string;
  readonly request: string;
  readonly housePage?: string;
}
