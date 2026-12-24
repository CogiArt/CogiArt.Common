// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * One connection to another app's tool server as the API lists it: never the token, only its last characters (displaySuffix). Next to
 * the server name and version seen at the last check stand the ones the owner accepted tools from; serverChanged is true when the seen
 * name differs (every tool is off then until accepted again). reachesOutside is the owner's switch. tokenExpiresUtc is when the other
 * app stops taking the token (null: not known). madeBySetup is true for a connection a setup made and renews by itself; then
 * tokenRenewedUtc is its last renewal and tokenRenewalFailedUtc since when renewing fails (null: it does not).
 */
import { McpClientConnectionStatus } from './mcp-client-connection-status.type';
import { McpClientToolCounts } from './mcp-client-tool-counts.interface';

export interface McpClientConnection {
  readonly id: string;
  readonly key: string;
  readonly name: string;
  readonly baseUrl: string;
  readonly displaySuffix: string;
  readonly tokenSetUtc: string;
  readonly enabled: boolean;
  readonly reachesOutside: boolean;
  readonly serverName: string | null;
  readonly serverVersion: string | null;
  readonly acceptedServerName: string | null;
  readonly acceptedServerVersion: string | null;
  readonly serverChanged: boolean;
  readonly protocolVersion: string | null;
  readonly scopesSeen: readonly string[] | null;
  readonly lastCheckedUtc: string | null;
  readonly lastStatus: McpClientConnectionStatus;
  readonly toolCounts: McpClientToolCounts;
  readonly tokenExpiresUtc: string | null;
  readonly tokenRenewedUtc: string | null;
  readonly tokenRenewalFailedUtc: string | null;
  readonly madeBySetup: boolean;
}
