// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The answer of a test or a tool refresh: the status (a failed check is a status, not an error), what the server said about itself,
 * how long it took and, for a refresh, the tools (null for a test).
 */
import { McpClientConnectionStatus } from './mcp-client-connection-status.type';
import { McpClientTool } from './mcp-client-tool.interface';

export interface McpClientCheckResult {
  readonly status: McpClientConnectionStatus;
  readonly serverName: string | null;
  readonly serverVersion: string | null;
  readonly protocolVersion: string | null;
  readonly durationMs: number;
  readonly tools?: readonly McpClientTool[] | null;
}
