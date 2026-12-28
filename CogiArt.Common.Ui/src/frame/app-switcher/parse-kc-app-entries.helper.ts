// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Reads the answer about the other apps. An entry counts only with a name and an https origin in the spelling URL.origin writes: no
 * path, user info, query or fragment. Http to this computer counts only while the house itself, which the app's server names from its
 * own link, runs that way. Anything else is left out; nothing throws. parseKcFrameOrigin reads the frame around the apps out of the
 * same answer: only next to the house and by the same rule about http.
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

export function parseKcFrameOrigin(answer: unknown): string | null {
  const origin = typeof answer === 'object' && answer !== null ? parseKcHouseOrigin((answer as Record<string, unknown>)['frame']) : null;
  const house = parseKcAppEntries(answer).find((entry) => entry.role === KC_HOUSE_ROLE);
  if (origin === null || house === undefined) return null;
  return !house.origin.startsWith(HTTPS) || origin.startsWith(HTTPS) ? origin : null;
}

export function parseKcAppEntries(answer: unknown): readonly KcAppEntry[] {
  const apps: unknown = typeof answer === 'object' && answer !== null ? (answer as Record<string, unknown>)['apps'] : null;
  if (!Array.isArray(apps)) return [];
  const entries = apps.flatMap(entryOf);
  const isHttps = (entry: KcAppEntry): boolean => entry.origin.startsWith(HTTPS);
  const house = entries.find((entry) => entry.role === KC_HOUSE_ROLE);
  return house === undefined || isHttps(house) ? entries.filter(isHttps) : entries;
}
