// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The session routes of the Auth area below the app's API base (KC_API_BASE).
 */
export const AuthRoutes = {
  STATE: '/session',
  SETUP_CODE: '/session/setup/code',
  SETUP_AUTHENTICATOR: '/session/setup/authenticator',
  SETUP: '/session/setup',
  LOGIN: '/session/login',
  LOGOUT: '/session/logout',
  EVENTS: '/session/events',
  EVENTS_RESET: '/session/events/reset',
  STEP_UP: '/session/step-up',
  SECOND_FACTOR: '/session/second-factor',
  TOTP_ENROLMENT: '/session/totp/enrolment',
  TOTP: '/session/totp',
  TOTP_DISABLE: '/session/totp/disable',
  RECOVERY_CODES: '/session/recovery-codes',
  PASSKEYS: '/session/passkeys',
  NOTICES: '/session/notices',
  NOTICES_SEEN: '/session/notices/seen',
} as const;

export const FRESH_SIGN_IN_HEADER = 'X-Kc-Fresh-Sign-In';
export const FRESH_SIGN_IN_REQUIRED = 'required';
export const NOT_FROM_HERE_VALUE = 'not-from-here';
/** The server takes this step only on its own page: a frame was refused. */
export const OWN_PAGE_VALUE = 'own-page';
export const HOUSE_UNREACHABLE_VALUE = 'house-unreachable';
export const RETRY_AFTER_HEADER = 'Retry-After';