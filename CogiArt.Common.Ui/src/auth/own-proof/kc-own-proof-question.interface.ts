// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface KcOwnProofQuestion {
  readonly mode: 'confirm' | 'locked' | 'no-authenticator';
  readonly lines: readonly string[];
  readonly errorKey: string | null;
}
