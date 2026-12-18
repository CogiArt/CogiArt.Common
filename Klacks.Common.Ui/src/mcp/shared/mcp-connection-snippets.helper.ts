// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Builds the two connection examples of the token card from the public address of the app and the settings of the MCP endpoint: a
 * JSON configuration block and a command line. Both carry the placeholder MCP_TOKEN_PLACEHOLDER where the token goes; a real token
 * never enters a snippet.
 * @param baseUrl - The public address of the app, with or without a trailing slash
 * @param settings - The route and the server name of the MCP endpoint
 */
import { McpSettings } from './mcp-settings.interface';

export const MCP_TOKEN_PLACEHOLDER = '<TOKEN>';
const JSON_INDENT = 2;

export function mcpEndpointUrl(baseUrl: string, route: string): string {
  return `${baseUrl.replace(/\/+$/, '')}${route.startsWith('/') ? route : `/${route}`}`;
}

export function mcpJsonSnippet(baseUrl: string, settings: Pick<McpSettings, 'route' | 'serverName'>): string {
  return JSON.stringify(
    {
      mcpServers: {
        [settings.serverName]: {
          type: 'http',
          url: mcpEndpointUrl(baseUrl, settings.route),
          headers: { Authorization: `Bearer ${MCP_TOKEN_PLACEHOLDER}` },
        },
      },
    },
    null,
    JSON_INDENT,
  );
}

export function mcpCliSnippet(baseUrl: string, settings: Pick<McpSettings, 'route' | 'serverName'>): string {
  return `claude mcp add --transport http ${settings.serverName} ${mcpEndpointUrl(baseUrl, settings.route)} --header "Authorization: Bearer ${MCP_TOKEN_PLACEHOLDER}"`;
}
