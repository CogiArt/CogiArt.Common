// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The routes of the McpClient area below the app's API base (KC_API_BASE); every id is URL-encoded as one path segment. No route ever
 * carries a token.
 */
export const McpClientRoutes = {
  SETTINGS: '/mcp-client/settings',
  CONNECTIONS: '/mcp-client/connections',
  TOOLS: '/mcp-client/tools',
  AUDIT: '/mcp-client/audit',
} as const;

const ENDPOINT_SEGMENT = 'endpoint';
const SECRET_SEGMENT = 'token';
const TEST_SEGMENT = 'test';
const TOOLS_SEGMENT = 'tools';
const REFRESH_SEGMENT = 'tools/refresh';
const POLICY_SEGMENT = 'policy';

export const mcpClientConnectionRoute = (connectionId: string): string => `${McpClientRoutes.CONNECTIONS}/${encodeURIComponent(connectionId)}`;
export const mcpClientEndpointRoute = (connectionId: string): string => `${mcpClientConnectionRoute(connectionId)}/${ENDPOINT_SEGMENT}`;
export const mcpClientSecretRoute = (connectionId: string): string => `${mcpClientConnectionRoute(connectionId)}/${SECRET_SEGMENT}`;
export const mcpClientTestRoute = (connectionId: string): string => `${mcpClientConnectionRoute(connectionId)}/${TEST_SEGMENT}`;
export const mcpClientToolsRoute = (connectionId: string): string => `${mcpClientConnectionRoute(connectionId)}/${TOOLS_SEGMENT}`;
export const mcpClientRefreshRoute = (connectionId: string): string => `${mcpClientConnectionRoute(connectionId)}/${REFRESH_SEGMENT}`;
export const mcpClientPolicyRoute = (toolId: string): string => `${McpClientRoutes.TOOLS}/${encodeURIComponent(toolId)}/${POLICY_SEGMENT}`;

export const MCP_CLIENT_FRESH_SIGN_IN_HEADER = 'X-Kc-Fresh-Sign-In';
export const MCP_CLIENT_FRESH_SIGN_IN_REQUIRED = 'required';
export const MCP_CLIENT_HASHED_TOOL_KEY_PREFIX = 'hmac:';
