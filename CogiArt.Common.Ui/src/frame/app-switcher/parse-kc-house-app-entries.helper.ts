// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Reads what the house says about its own connected apps, by the rules of parseKcAppEntries. The house is the page itself here, so http
 * to this computer counts only while the page runs that way, and no app can pass for the house.
 * @param answer - The body of the answer, whatever it is
 * @param pageOrigin - location.origin of the page
 */
import { parseKcHouseOrigin } from '../../house-way/kc-house-origin.helper';
import { KcAppEntry } from './kc-app-entry.interface';
import { KC_HOUSE_ROLE } from './kc-app-switcher.constants';
import { isKcHttpsEntry, readKcAppEntries } from './parse-kc-app-entries.helper';

const PLAIN_PREFIX = 'http:';

export function parseKcHouseAppEntries(answer: unknown, pageOrigin: string | undefined): readonly KcAppEntry[] {
  const plainPage = parseKcHouseOrigin(pageOrigin)?.startsWith(PLAIN_PREFIX) === true;
  return readKcAppEntries(answer).filter(
    (entry) => entry.role !== KC_HOUSE_ROLE && entry.origin !== pageOrigin && (plainPage || isKcHttpsEntry(entry)),
  );
}
