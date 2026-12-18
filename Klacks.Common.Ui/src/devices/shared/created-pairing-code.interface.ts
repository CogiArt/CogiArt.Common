// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * A new pairing code, sent once: the code in two groups, when it stops working and the link that opens the app's client (null when the
 * app has no link scheme).
 */
export interface CreatedPairingCode {
  readonly code: string;
  readonly expiresUtc: string;
  readonly link: string | null;
}
