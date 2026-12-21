// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The outcome of a write of the token card: the created token (only for a create), or the i18n keys of the refusal (per field for
 * a 400, for the whole card otherwise), or that the session ended (no text then).
 */
import { CreatedMcpToken } from './created-mcp-token.interface';

export interface McpWriteResult {
  readonly created: CreatedMcpToken | null;
  readonly labelErrorKey: string | null;
  readonly scopeErrorKey: string | null;
  readonly errorKey: string | null;
  readonly sessionEnded: boolean;
  readonly handledByApp?: boolean;
}
