// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * What a test or tool refresh gave the card: the check (its status is a state, not an error; null when the request was refused) and the
 * outcome of the request.
 */
import { McpClientCheckResult } from '../shared/mcp-client-check-result.interface';
import { McpClientWriteResult } from '../shared/mcp-client-write-result.interface';

export interface McpClientCheckAnswer {
  readonly check: McpClientCheckResult | null;
  readonly result: McpClientWriteResult;
}
