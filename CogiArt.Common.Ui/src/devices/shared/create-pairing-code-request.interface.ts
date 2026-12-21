// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The body of a pairing code request: the owner's name for the device to come (optional) and its scope (optional, the default scope
 * otherwise).
 */
export interface CreatePairingCodeRequest {
  readonly label?: string;
  readonly scope?: string;
}
