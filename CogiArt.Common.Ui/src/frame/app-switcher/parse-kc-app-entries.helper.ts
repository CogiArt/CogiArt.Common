// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Reads the answer about the other apps. An entry counts only with a name and an https origin in the spelling URL.origin writes: no
 * path, user info, query or fragment. Http to this computer counts only while the house itself, which the app's server names from its
 * own link, runs that way. Anything else is left out; nothing throws.
 * @param answer - The body of the answer, whatever it is
 */
import { parseKcHouseOrigin } from '../../house-way/kc-house-origin.helper';
import { KcAppEntry } from './kc-app-entry.interface';
import { KC_HOUSE_ROLE } from './kc-app-switcher.constants';

const HTTPS = 'https://';

function entryOf(value: unknown): KcAppEntry[] {
  if (typeof value !== 'object' || value === null) return [];
  const { name, role, origin } = value as Record<string, unknown>;
  const cleanOrigin = parseKcHouseOrigin(origin);
  if (typeof name !== 'string' || name.trim() === '' || cleanOrigin === null) return [];
  return [{ name: name.trim(), role: typeof role === 'string' ? role : null, origin: cleanOrigin }];
}

/** Every entry with a name and a clean origin, http to this computer included; the caller decides whether that may count. */
export function readKcAppEntries(answer: unknown): readonly KcAppEntry[] {
  const apps: unknown = typeof answer === 'object' && answer !== null ? (answer as Record<string, unknown>)['apps'] : null;
  return Array.isArray(apps) ? apps.flatMap(entryOf) : [];
}

export const isKcHttpsEntry = (entry: KcAppEntry): boolean => entry.origin.startsWith(HTTPS);

export function parseKcAppEntries(answer: unknown): readonly KcAppEntry[] {
  const entries = readKcAppEntries(answer);
  const house = entries.find((entry) => entry.role === KC_HOUSE_ROLE);
  return house === undefined || isKcHttpsEntry(house) ? entries.filter(isKcHttpsEntry) : entries;
}
