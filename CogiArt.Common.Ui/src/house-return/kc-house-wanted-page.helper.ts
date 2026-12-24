// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The page the owner wanted when the sign-in began, kept in this tab until the way back. It is only the return target the app
 * already names in its address (returnUrl), never the current address, else the start page. Only a path of the app itself is kept
 * or taken: one slash first, no second one, no backslash and no space, and never the return page.
 * @param page - Location of the page the sign-in began on
 * @param path - A return target
 */
import { KC_HOUSE_RETURN_PATH } from '../house-way/kc-house.constants';

const WANTED_KEY = 'kc-house-wanted';
const RETURN_PARAM = 'returnUrl';
const START_PAGE = '/';
const OWN_PATH = /^\/(?!\/)[^\\\s]*$/;

const isOwnPage = (path: string): boolean => OWN_PATH.test(path) && !path.startsWith(KC_HOUSE_RETURN_PATH);

export function kcHouseReturnTarget(page: { readonly search: string }): string {
  const target = new URLSearchParams(page.search).get(RETURN_PARAM);
  return target !== null && isOwnPage(target) ? target : START_PAGE;
}

/** The query that takes a return target along to another host name. */
export function kcHouseReturnQuery(path: string): string {
  return path === START_PAGE ? '' : `?${RETURN_PARAM}=${encodeURIComponent(path)}`;
}

export function keepKcHouseWanted(path: string): void {
  if (path === START_PAGE) forgetKcHouseWanted();
  else globalThis.sessionStorage.setItem(WANTED_KEY, path);
}

export function forgetKcHouseWanted(): void {
  globalThis.sessionStorage.removeItem(WANTED_KEY);
}

export function takeKcHouseWanted(): string {
  const path = globalThis.sessionStorage.getItem(WANTED_KEY);
  forgetKcHouseWanted();
  return path !== null && isOwnPage(path) ? path : START_PAGE;
}
