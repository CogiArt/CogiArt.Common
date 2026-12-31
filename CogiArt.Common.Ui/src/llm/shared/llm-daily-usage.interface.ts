// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/** Today's count of the model calls; `counted` is false when the app does not count. */
export interface LlmDailyUsage {
  readonly counted: boolean;
  readonly inputTokens: number;
  readonly outputTokens: number;
  readonly calls: number;
  readonly failedCalls: number;
  readonly estimatedCalls: number;
}
