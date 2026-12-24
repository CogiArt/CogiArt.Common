// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/** What an app's return page finds in its fragment. */
export type KcHouseReturn =
  | { readonly way: 'back'; readonly attemptId: string; readonly release: string; readonly restricted: boolean }
  | { readonly way: 'refused' }
  | { readonly way: 'once'; readonly value: string }
  | { readonly way: 'proof'; readonly value: string | null };
