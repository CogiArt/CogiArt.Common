// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Fixed values of the app frame: the two pages every app has at the foot of the rail (their id and default path) and the
 * highest count the bell badge spells out.
 */
export const KC_FRAME_FIXED_PAGE = {
  PROFILE: { id: 'profile', path: '/profile' },
  SETTINGS: { id: 'settings', path: '/settings' },
} as const;

export const KC_FRAME_BADGE_LIMIT = 99;
