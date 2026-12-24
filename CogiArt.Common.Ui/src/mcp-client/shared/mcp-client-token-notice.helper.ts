// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * What the card has to say about the token of a connection, the most urgent thing only: it has expired, renewing it fails, or it ends
 * within TOKEN_WARNING_DAYS. A connection that is switched off gets no notice (nothing uses or renews it), nor does an unknown end.
 * The text depends on who has to act: the setup's connection is connected again by the setup, any other one gets a new token by hand.
 */
import { McpClientConnection } from './mcp-client-connection.interface';

export const TOKEN_WARNING_DAYS = 14;
const DAY_MS = 86_400_000;

export interface McpClientTokenNotice {
  readonly key: string;
  readonly dateUtc: string;
  readonly expired: boolean;
}

export function mcpClientTokenNotice(connection: McpClientConnection, now: number): McpClientTokenNotice | null {
  if (!connection.enabled) return null;
  const expires = connection.tokenExpiresUtc ?? null;
  const left = expires === null ? null : Date.parse(expires) - now;
  if (expires !== null && left !== null && left <= 0) {
    const key = connection.madeBySetup ? 'mcp-client.token.expired-setup' : 'mcp-client.token.expired';
    return { key, dateUtc: expires, expired: true };
  }

  const failed = connection.tokenRenewalFailedUtc ?? null;
  if (failed !== null) return { key: 'mcp-client.token.renewal-failed', dateUtc: failed, expired: false };
  if (expires === null || left === null || left > TOKEN_WARNING_DAYS * DAY_MS) return null;
  const key = connection.madeBySetup ? 'mcp-client.token.ends-soon-setup' : 'mcp-client.token.ends-soon';
  return { key, dateUtc: expires, expired: false };
}
