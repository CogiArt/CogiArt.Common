// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The routes of the shared sign-in below the app's API base (KC_API_BASE) and how long a page waits for the shell: a little longer
 * than the shell's own limits, since the shell answers nothing for an attempt it dropped.
 */
export const KcLinkedSignInRoutes = {
  START: '/app-link/sign-in/start',
  FINISH: '/app-link/sign-in/finish',
  SOURCE_NAME: '/app-link/sign-in/source',
  APPROVE: '/app-link/sign-in/approve',
} as const;

export const KcSignInRefusal = { UNREACHABLE: 'unreachable', SIGN_OUT_PENDING: 'sign-out-pending', TOO_MANY: 'too-many' } as const;

export const KC_SIGN_IN_SILENT_WAIT_MS = 20_000;
export const KC_SIGN_IN_VISIBLE_WAIT_MS = 310_000;
export const KC_SIGN_IN_UNAUTHORIZED_PAUSE_MS = 60_000;
