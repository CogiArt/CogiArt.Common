// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The texts of a notice by the kind the API names: what happened and what to do when it was not the owner. A kind that is missing
 * here (an API newer than the page) gets OWNER_NOTICE_OTHER_KEYS.
 */
export const OWNER_NOTICE_KEYS: Readonly<Record<string, { readonly what: string; readonly act: string }>> = {
  AppConnected: { what: 'auth.notices.app-connected', act: 'auth.notices.app-connected-act' },
  ConnectedToHouse: { what: 'auth.notices.connected-to-house', act: 'auth.notices.connected-to-house-act' },
  AiAddressChanged: { what: 'auth.notices.ai-address-changed', act: 'auth.notices.ai-address-changed-act' },
  HouseCredentialsChanged: { what: 'auth.notices.house-credentials-changed', act: 'auth.notices.house-credentials-changed-act' },
  HouseUnreachable: { what: 'auth.notices.house-unreachable', act: 'auth.notices.house-unreachable-act' },
  HouseReachableAgain: { what: 'auth.notices.house-reachable-again', act: 'auth.notices.house-reachable-again-act' },
  HouseLinkEnded: { what: 'auth.notices.house-link-ended', act: 'auth.notices.house-link-ended-act' },
  HouseCredentialsNotNamed: { what: 'auth.notices.house-credentials-not-named', act: 'auth.notices.house-credentials-not-named-act' },
};

export const OWNER_NOTICE_OTHER_KEYS = { what: 'auth.notices.other', act: 'auth.notices.other-act' } as const;
