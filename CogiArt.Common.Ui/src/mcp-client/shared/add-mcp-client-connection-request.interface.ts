// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The body of a new connection: the short key, the owner's name, the address of the other app's tool server and its token (sent once,
 * never kept by the card).
 */
export interface AddMcpClientConnectionRequest {
  readonly key: string;
  readonly name: string;
  readonly baseUrl: string;
  readonly token: string;
  readonly reachesOutside: boolean;
}
