// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * How a small window hands the action it shows to the whole page of the same address. The app fixes the page; nothing of an address
 * or a message chooses it.
 */
export interface KcOwnProofWholePage {
  /** Path and query of the page, which reads the action anew from the server; null when there is nothing to hand over. */
  address(): string | null;
  /** Ends the small window; it has sent nothing. */
  leave(): void;
}
