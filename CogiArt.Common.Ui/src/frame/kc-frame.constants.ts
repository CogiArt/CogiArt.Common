// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Fixed values of the app frame: the two pages every app has at the foot of the rail (their id and default path), the
 * highest count the bell badge spells out, the id of the main area (a floating bar takes the bounds of its drag from it) and the
 * id of the panel of the bell.
 */
export const KC_FRAME_FIXED_PAGE = {
  PROFILE: { id: 'profile', path: '/profile' },
  SETTINGS: { id: 'settings', path: '/settings' },
} as const;

export const KC_FRAME_BADGE_LIMIT = 99;

export const KC_FRAME_MAIN_ID = 'main-content';
export const KC_FRAME_NOTIFICATIONS_PANEL_ID = 'kc-frame-notifications-panel';
