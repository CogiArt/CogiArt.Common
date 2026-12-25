// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Texts the connections card shows but every app words itself, because they say what the app does with the other apps' tools and
 * where their data goes (for example through the app's AI provider); each app's language files must contain them (check with
 * missingRequiredAppKeys). Optional: mcp-client.app.connection-hint, where the owner finds a token in the other app; the add panel shows
 * it only when the app brings it.
 */
export const MCP_CLIENT_REQUIRED_APP_KEYS: readonly string[] = ['mcp-client.app.data-flow', 'mcp-client.app.data-flow-short', 'mcp-client.app.intro'];

export const MCP_CLIENT_OPTIONAL_APP_KEYS: readonly string[] = ['mcp-client.app.connection-hint'];
