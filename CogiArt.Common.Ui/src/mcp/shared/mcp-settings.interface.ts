// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * What the API tells about its MCP endpoint and the rules for tokens.
 * @param route - The path of the MCP endpoint on the public address of the app, e.g. "/mcp"
 * @param serverName - The name under which an AI tool lists this server
 * @param tokenPrefix - The fixed start of every token
 * @param scopes - The scopes a token can get; empty when the app offers none
 * @param defaultScope - The scope that is chosen first; null when there is none
 * @param tokenLifetimeDays - How many days a token works
 * @param maxActiveTokensPerOwner - How many active tokens one owner may have
 * @param confirmScopes - Scopes a token gets only with the owner's explicit confirmation; missing or empty when none
 * @param callCountWindowDays - The days the call count of the list looks back; missing or null when the app counts no calls
 */
export interface McpSettings {
  readonly route: string;
  readonly serverName: string;
  readonly tokenPrefix: string;
  readonly scopes: readonly string[];
  readonly defaultScope: string | null;
  readonly tokenLifetimeDays: number;
  readonly maxActiveTokensPerOwner: number;
  readonly confirmScopes?: readonly string[] | null;
  readonly callCountWindowDays?: number | null;
}
