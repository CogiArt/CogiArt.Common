// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Gives an address that came from a server only when it is an http or https one, so it can be a link.
 * @param address - The address, or null
 */
const WEB_ADDRESS = /^https?:\/\//i;

export function safeWebAddress(address: string | null): string | null {
  return address !== null && WEB_ADDRESS.test(address) ? address : null;
}
