// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Reads an origin in the one spelling the house compares as text: what URL.origin writes, https, or http for this computer only.
 * @param value - What the shell or a server said
 */
const THIS_COMPUTER: ReadonlySet<string> = new Set(['127.0.0.1', '[::1]', 'localhost']);

export function parseKcHouseOrigin(value: unknown): string | null {
  if (typeof value !== 'string' || !URL.canParse(value)) return null;
  const { origin, protocol, hostname } = new URL(value);
  const allowed = protocol === 'https:' || (protocol === 'http:' && THIS_COMPUTER.has(hostname));
  return allowed && origin === value ? value : null;
}
