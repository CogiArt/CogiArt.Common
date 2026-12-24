// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The page the owner wanted when the sign-in began, kept in this tab until the way back. Only a path of the app itself is kept or
 * taken: one slash first, no second one, no backslash and no space, and never the return page.
 * @param page - Path and query of the page the sign-in began on
 */
import { KC_HOUSE_RETURN_PATH } from '../house-way/kc-house.constants';

const WANTED_KEY = 'kc-house-wanted';
const OWN_PATH = /^\/(?!\/)[^\\\s]*$/;

const isOwnPage = (path: string): boolean => OWN_PATH.test(path) && !path.startsWith(KC_HOUSE_RETURN_PATH);

export function keepKcHouseWanted(page: { readonly pathname: string; readonly search: string }): void {
  const path = `${page.pathname}${page.search}`;
  if (isOwnPage(path)) globalThis.sessionStorage.setItem(WANTED_KEY, path);
}

export function takeKcHouseWanted(): string | null {
  const path = globalThis.sessionStorage.getItem(WANTED_KEY);
  globalThis.sessionStorage.removeItem(WANTED_KEY);
  return path !== null && isOwnPage(path) ? path : null;
}
