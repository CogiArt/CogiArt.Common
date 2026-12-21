// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { McpClientAuditEntry } from './mcp-client-audit-entry.interface';

export interface McpClientAuditPage {
  readonly items: readonly McpClientAuditEntry[];
  readonly total: number;
}
