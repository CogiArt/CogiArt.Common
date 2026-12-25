// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * A tool of a connection as the API lists it: what the server lists now, its state, the stored, effective and suggested policy, whether
 * Allowed is possible, the fingerprint of what is shown (sent back with a policy so the owner accepts exactly what was seen), the
 * accepted snapshot (null before the first acceptance), why it is unusable, the times and whether the program's own list of reading tools of
 * this known app names it and whether it belongs to a known app at all (same rule). Title, description and schema come from the
 * other app and are shown as plain text only.
 */
import { McpClientAcceptedTool } from './mcp-client-accepted-tool.interface';
import { McpClientToolHints } from './mcp-client-tool-hints.interface';
import { McpClientToolPolicy } from './mcp-client-tool-policy.type';
import { McpClientToolState } from './mcp-client-tool-state.type';
import { McpClientUnusableReason } from './mcp-client-unusable-reason.type';

export interface McpClientTool {
  readonly id: string;
  readonly name: string;
  readonly title: string | null;
  readonly description: string;
  readonly inputSchema: unknown;
  readonly hints: McpClientToolHints;
  readonly state: McpClientToolState;
  readonly policy: McpClientToolPolicy;
  readonly effectivePolicy: McpClientToolPolicy;
  readonly suggestedPolicy: McpClientToolPolicy;
  readonly mayBeAllowed: boolean;
  readonly seenFingerprint: string;
  readonly accepted: McpClientAcceptedTool | null;
  readonly unusableReason: McpClientUnusableReason | null;
  readonly firstSeenUtc: string;
  readonly lastSeenUtc: string;
  readonly acceptedUtc: string | null;
  readonly goneUtc: string | null;
  readonly onReadingList?: boolean;
  readonly knownApp?: boolean;
}
