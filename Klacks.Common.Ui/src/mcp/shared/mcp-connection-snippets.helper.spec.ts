// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { mcpCliSnippet, mcpEndpointUrl, mcpJsonSnippet, MCP_TOKEN_PLACEHOLDER } from './mcp-connection-snippets.helper';

const SETTINGS = { route: '/mcp', serverName: 'demo-server' };

describe('MCP connection snippets', () => {
  it.each([
    ['http://localhost:5180', '/mcp'],
    ['http://localhost:5180/', '/mcp'],
    ['http://localhost:5180', 'mcp'],
  ])('joins the public address %s and the route %s to one address', (base, route) => {
    expect(mcpEndpointUrl(base, route)).toBe('http://localhost:5180/mcp');
  });

  it('builds a JSON block with the server name, the address and the placeholder in the Authorization header', () => {
    const snippet = JSON.parse(mcpJsonSnippet('http://localhost:5180', SETTINGS)) as unknown;

    expect(snippet).toEqual({
      mcpServers: {
        'demo-server': {
          type: 'http',
          url: 'http://localhost:5180/mcp',
          headers: { Authorization: `Bearer ${MCP_TOKEN_PLACEHOLDER}` },
        },
      },
    });
  });

  it('builds a command line with the server name, the address and the placeholder', () => {
    expect(mcpCliSnippet('http://localhost:5180', SETTINGS)).toBe(
      'claude mcp add --transport http demo-server http://localhost:5180/mcp --header "Authorization: Bearer <TOKEN>"',
    );
  });
});
