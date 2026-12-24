// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The fixed values of the sign-in at the house in a plain browser.
 * @param KC_HOUSE_PAGE_PATH - The page of the house that answers a request
 * @param KC_HOUSE_RETURN_PATH - The page of every app the answer comes back to
 * @param KcHouseRoutes - The routes of the house below its API base
 * @param KC_HOUSE_REQUEST_MS - How long a taken request can be answered
 * @param KC_HOUSE_MAY_NOT_ALLOW_KEY - Text key of why this session cannot allow a proof
 */
import { KcLinkedSignInRoutes } from '../auth/linked-sign-in/kc-linked-sign-in.constants';

export const KC_HOUSE_PAGE_PATH = '/allow';
export const KC_HOUSE_RETURN_PATH = '/from-house';
export const KC_HOUSE_REQUEST_MS = 300_000;
/** The sentence for the owner where mayAllow of the way service is false. */
export const KC_HOUSE_MAY_NOT_ALLOW_KEY = 'auth.house.restricted-proof';

export const KcHouseRoutes = {
  APPROVE: KcLinkedSignInRoutes.APPROVE,
  APPROVE_FRESH: '/app-link/sign-in/approve-fresh',
  REFUSE: '/app-link/sign-in/refuse',
} as const;
