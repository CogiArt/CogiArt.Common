// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * What the device card needs to know about the Devices area: the server origin a client must confirm, the link scheme of the app's
 * client (null without one), the scopes a device may hold and the default, how long a code lives, how many devices may be active and
 * after how many unused days a device expires.
 */
export interface DevicesSettings {
  readonly serverOrigin: string;
  readonly linkScheme: string | null;
  readonly scopes: readonly string[];
  readonly defaultScope: string | null;
  readonly pairingCodeLifetimeMinutes: number;
  readonly maxActiveDevices: number;
  readonly idleExpiryDays: number;
}
