// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The address inside a frame of a page named in the one list, or null for a role or a name the list does not hold.
 * @param role - The role of the app
 * @param page - The name of the page
 */
import { KC_SHOWN_APPS, KC_SHOWN_PAGES } from './kc-shell-pages.constants';

export function kcShownAddress(role: string, page: string): string | null {
  if (!Object.hasOwn(KC_SHOWN_PAGES, role)) return null;
  const key = role as keyof typeof KC_SHOWN_PAGES;
  return Object.hasOwn(KC_SHOWN_PAGES[key], page) ? `/${KC_SHOWN_APPS[key]}/${KC_SHOWN_PAGES[key][page]}` : null;
}
