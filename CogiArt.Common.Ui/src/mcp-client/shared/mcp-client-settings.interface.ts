// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * What the connections card needs to know about the area: the https hosts the app allows (empty: only http addresses on the computer
 * running the app), whether such plain http addresses are allowed at all (not on a server), the deadline of one call, the largest answer, the calls one run may make, the calls running at once and the most
 * connections.
 */
export interface McpClientSettings {
  readonly allowedHttpsHosts: readonly string[];
  readonly callDeadlineSeconds: number;
  readonly maxResponseBytes: number;
  readonly maxToolCallsPerRun: number;
  readonly maxConcurrentCalls: number;
  readonly maxConnections: number;
  readonly plainHttpAllowed: boolean;
}
