// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * One paired device as the API lists it: the client's own name, the owner's label, the platform words (null when unknown), the scope,
 * the last four characters of its token, the state, the times, the address of the last written use (or of the pairing) and the browser
 * origin it is bound to (null for a desktop client). Never the token.
 */
import { DeviceState } from './device-state.type';

export interface PairedDevice {
  readonly id: string;
  readonly name: string;
  readonly label: string | null;
  readonly os: string | null;
  readonly arch: string | null;
  readonly scope: string;
  readonly displaySuffix: string;
  readonly state: DeviceState;
  readonly createdUtc: string;
  readonly lastUsedUtc: string | null;
  readonly revokedUtc: string | null;
  readonly lastSeenIp: string | null;
  readonly origin: string | null;
}
