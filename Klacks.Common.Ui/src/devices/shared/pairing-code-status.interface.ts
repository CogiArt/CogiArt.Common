// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Where the owner's pairing code stands (the API never sends the code again): its state, when it stops working and, once paired, the
 * device made from it.
 */
import { PairingCodeState } from './pairing-code-state.type';

export interface PairingCodeStatus {
  readonly state: PairingCodeState;
  readonly expiresUtc: string | null;
  readonly deviceId: string | null;
}
