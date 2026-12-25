// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The text about the house that fits what is known: without a name (the app is not connected yet, or nothing answered) one that
 * neither puts a name in quotation marks nor speaks of connected apps.
 * @param key - The text with the name of the house
 * @param name - The name the house gave; null while none is known
 */
const WITHOUT_NAME: Readonly<Record<string, string>> = {
  'auth.house.going': 'auth.house.going-generic',
  'auth.house.not-linked': 'auth.house.not-linked-generic',
};

export function kcHouseTextKey(key: string, name: string | null | undefined): string {
  return name ? key : (WITHOUT_NAME[key] ?? key);
}
