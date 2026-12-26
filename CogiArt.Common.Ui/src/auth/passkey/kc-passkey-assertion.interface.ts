// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/** What proves one request with a passkey. */
export interface KcPasskeyAssertion {
  readonly challengeId: string;
  readonly credential: Record<string, unknown>;
}
