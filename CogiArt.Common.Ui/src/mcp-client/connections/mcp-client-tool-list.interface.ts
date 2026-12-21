// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The tools the API listed, with the connection they belong to, so a panel never shows the tools of another connection.
 */
import { McpClientTool } from '../shared/mcp-client-tool.interface';

export interface McpClientToolList {
  readonly connectionId: string | null;
  readonly tools: readonly McpClientTool[];
}
