// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * How many tools of a connection are accepted, new (never accepted), changed since they were accepted, gone from the server or unusable.
 */
export interface McpClientToolCounts {
  readonly accepted: number;
  readonly new: number;
  readonly changed: number;
  readonly gone: number;
  readonly unusable: number;
}
