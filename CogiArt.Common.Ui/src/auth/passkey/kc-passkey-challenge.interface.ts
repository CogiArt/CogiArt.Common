// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/** A challenge of the server with the WebAuthn options it belongs to, byte fields in base64url. */
export interface KcPasskeyChallenge {
  readonly challengeId: string;
  readonly options: Record<string, unknown>;
  readonly expiresUtc: string;
}
