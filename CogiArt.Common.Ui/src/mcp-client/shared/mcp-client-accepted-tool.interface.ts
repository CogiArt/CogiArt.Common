// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The snapshot of a tool the owner accepted: the title, description and input schema the owner saw then.
 */
export interface McpClientAcceptedTool {
  readonly title: string | null;
  readonly description: string;
  readonly inputSchema: unknown;
}
