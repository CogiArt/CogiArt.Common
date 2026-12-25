// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * One place the switcher leads to: another app or the house, in one form.
 * @param name - Shown as plain text
 * @param role - Picks icon and colour, nothing else; null or an unknown one shows the first letter of the name
 * @param origin - An origin, checked before it is linked: https, or http to this computer while the house runs that way
 */
export interface KcAppEntry {
  readonly name: string;
  readonly role: string | null;
  readonly origin: string;
}
