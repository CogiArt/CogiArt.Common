// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * One audit row: when, what kind, the connection and tool, the outcome name (a connection status for a test or refresh, a call outcome
 * for a call or confirmation, null for a management row), the policy, the duration, the sizes and the HMACs of arguments and result
 * (never the arguments or the result themselves).
 */
import { McpClientAuditKind } from './mcp-client-audit-kind.type';
import { McpClientToolPolicy } from './mcp-client-tool-policy.type';

export interface McpClientAuditEntry {
  readonly id: number;
  readonly occurredUtc: string;
  readonly kind: McpClientAuditKind;
  readonly connectionId: string | null;
  readonly connectionName: string;
  readonly toolName: string | null;
  readonly runId: string | null;
  readonly outcome: string | null;
  readonly policy: McpClientToolPolicy | null;
  readonly durationMs: number;
  readonly requestBytes: number | null;
  readonly responseBytes: number | null;
  readonly argumentsHmac: string | null;
  readonly resultHmac: string | null;
}
