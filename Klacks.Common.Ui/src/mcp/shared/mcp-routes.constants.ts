// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The MCP routes below the app's API base (KC_API_BASE), and the route of one token (the id is URL-encoded as one path segment).
 */
export const McpRoutes = {
  SETTINGS: '/mcp/settings',
  TOKENS: '/mcp/tokens',
} as const;

export const mcpTokenRoute = (tokenId: string): string => `${McpRoutes.TOKENS}/${encodeURIComponent(tokenId)}`;
