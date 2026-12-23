// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/** What the proof dialog says is about to happen: translation keys, the target in words and further lines. */
export interface KcOwnProofAction {
  readonly text: string;
  readonly button: string;
  readonly target?: string;
  /** Shown on a line of its own: the freely chosen name never says where data goes. */
  readonly host?: string;
  readonly lines?: readonly string[];
}
