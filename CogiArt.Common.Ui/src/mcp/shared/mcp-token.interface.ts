// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * One access token as the list shows it; the token itself is never part of it.
 * @param prefix - The fixed start of the token
 * @param displaySuffix - The last four characters of the token
 * @param callCount - Its calls in the app's count window; missing or null when the app counts no calls
 */
import { McpTokenState } from './mcp-token-state.type';

export interface McpToken {
  readonly id: string;
  readonly label: string;
  readonly prefix: string;
  readonly displaySuffix: string;
  readonly scope: string | null;
  readonly state: McpTokenState;
  readonly createdUtc: string;
  readonly expiresUtc: string;
  readonly lastUsedUtc: string | null;
  readonly revokedUtc: string | null;
  readonly callCount?: number | null;
}
