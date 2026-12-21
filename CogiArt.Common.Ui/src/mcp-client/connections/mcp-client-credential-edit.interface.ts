// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Which credentials form of a connection is open: replacing its token, or changing its address together with a new token.
 */
export interface McpClientCredentialEdit {
  readonly connectionId: string;
  readonly mode: 'secret' | 'address';
}
