// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface ConversationRetention {
  readonly days: number | null;
  readonly choices: readonly number[];
  readonly pendingDays: number | null;
  readonly pendingFromUtc: string | null;
  /** A change takes password and code in the request itself. */
  readonly proofPerChange: boolean;
}
