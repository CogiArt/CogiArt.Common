// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Keeps the entries whose name contains the term, letter case ignored; an empty term keeps every entry.
 * @param entries - The list as it is loaded
 * @param term - The trimmed search term
 * @param nameOf - Reads the name of one entry
 */
export const filterByName = <T>(entries: readonly T[], term: string, nameOf: (entry: T) => string): readonly T[] => {
  const needle = term.trim().toLocaleLowerCase();
  return needle.length === 0 ? entries : entries.filter((entry) => nameOf(entry).toLocaleLowerCase().includes(needle));
};
