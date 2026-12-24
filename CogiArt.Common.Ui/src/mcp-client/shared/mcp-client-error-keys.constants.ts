// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export const McpClientErrorKeys = {
  ACCESS_DATA_MOVED: 'mcp-client.error.access-data-moved',
  KEY: 'mcp-client.error.key',
  NAME: 'mcp-client.error.name',
  BASE_URL: 'mcp-client.error.base-url',
  BASE_URL_SERVER: 'mcp-client.error.base-url-server',
  TOKEN: 'mcp-client.error.token',
  POLICY: 'mcp-client.error.policy',
  TOO_MANY: 'mcp-client.error.too-many',
  TOOL_CHANGED: 'mcp-client.error.tool-changed',
  GONE: 'mcp-client.error.gone',
  FRESH_SIGN_IN: 'mcp-client.error.fresh-sign-in',
} as const;
