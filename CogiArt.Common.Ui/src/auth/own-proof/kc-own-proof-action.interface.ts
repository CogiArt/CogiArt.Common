// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/** What the proof dialog says is about to happen: translation keys, the target in words and further lines. */
export interface KcOwnProofAction {
  readonly text: string;
  readonly button: string;
  /** Instead of the usual words above the fields, for a yes that opens more than this one call. */
  readonly hint?: string;
  readonly target?: string;
  /** Shown on a line of its own: the freely chosen name never says where data goes. */
  readonly host?: string;
  readonly lines?: readonly string[];
  /** Says that the passkeys stay as they are, when there are any. */
  readonly passkeysStay?: boolean;
}
