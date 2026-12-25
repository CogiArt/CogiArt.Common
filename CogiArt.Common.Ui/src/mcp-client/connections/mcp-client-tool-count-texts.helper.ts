// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The parts of the tool line of a connection: the approved tools always, the new, changed, vanished and unusable ones only when
 * there are any.
 * @param counts - The tool counts of the connection
 */
import { McpClientToolCounts } from '../shared/mcp-client-tool-counts.interface';
import { McpClientToolCountText } from './mcp-client-tool-count-text.interface';

export function mcpClientToolCountTexts(counts: McpClientToolCounts): readonly McpClientToolCountText[] {
  const approved = { key: counts.accepted === 1 ? 'mcp-client.count.approved-one' : 'mcp-client.count.approved', count: counts.accepted };
  const others = [
    { key: 'mcp-client.count.new', count: counts.new },
    { key: 'mcp-client.count.changed', count: counts.changed },
    { key: 'mcp-client.count.gone', count: counts.gone },
    { key: 'mcp-client.count.unusable', count: counts.unusable },
  ];
  return [approved, ...others.filter((part) => part.count > 0)];
}
