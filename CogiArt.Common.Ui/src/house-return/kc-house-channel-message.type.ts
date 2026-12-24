// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * What the two tabs of a proof say to each other: the new tab asks who waits for its value, the waiting dialog says yes once, the
 * new tab names the attempt it started, and after the way back it says that the attempt is fresh.
 */
export type KcHouseChannelMessage =
  | { readonly type: 'who'; readonly value: string }
  | { readonly type: 'yes'; readonly value: string }
  | { readonly type: 'started'; readonly value: string; readonly attemptId: string }
  | { readonly type: 'fresh'; readonly attemptId: string };
