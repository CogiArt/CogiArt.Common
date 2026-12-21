// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The answer to creating a token: the secret is in it exactly once.
 * @param token - The full secret; the API never returns it again
 */
export interface CreatedMcpToken {
  readonly id: string;
  readonly label: string;
  readonly prefix: string;
  readonly displaySuffix: string;
  readonly scope: string | null;
  readonly createdUtc: string;
  readonly expiresUtc: string;
  readonly token: string;
}
