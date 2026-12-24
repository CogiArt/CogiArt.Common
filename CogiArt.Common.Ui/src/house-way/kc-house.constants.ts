// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The fixed values of the sign-in at the house in a plain browser.
 * @param KC_HOUSE_PAGE_PATH - The page of the house that answers a request
 * @param KC_HOUSE_RETURN_PATH - The page of every app the answer comes back to
 * @param KcHouseRoutes - The routes of the house below its API base
 */
export const KC_HOUSE_PAGE_PATH = '/allow';
export const KC_HOUSE_RETURN_PATH = '/from-house';

export const KcHouseRoutes = {
  APPROVE: '/app-link/sign-in/approve',
  APPROVE_FRESH: '/app-link/sign-in/approve-fresh',
  REFUSE: '/app-link/sign-in/refuse',
} as const;
