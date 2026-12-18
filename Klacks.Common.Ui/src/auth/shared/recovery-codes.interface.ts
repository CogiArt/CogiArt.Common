// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * New recovery codes, answered once (after the authenticator set-up or a renewal) and never again.
 */
export interface RecoveryCodes {
  readonly recoveryCodes: readonly string[];
}