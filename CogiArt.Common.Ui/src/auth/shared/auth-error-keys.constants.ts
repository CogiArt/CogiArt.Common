// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { RECOVERY_RESTRICTED_ERROR_KEY } from '../../core';

/**
 * The i18n keys of the refusals the Auth cards show (the recovery restriction uses the core text).
 */
export const AuthErrorKeys = {
  WRONG: 'auth.error.wrong',
  WRONG_PASSWORD: 'auth.error.wrong-password',
  CODE_REQUIRED: 'auth.error.code-required',
  CODE_WRONG: 'auth.error.code-wrong',
  TOO_MANY: 'auth.error.too-many',
  PASSWORD_RULES: 'auth.error.password-rules',
  PASSWORD_MISMATCH: 'auth.error.password-mismatch',
  SETUP_CODE: 'auth.error.setup-code',
  NO_ENROLMENT: 'auth.error.no-enrolment',
  NOT_POSSIBLE: 'auth.error.not-possible',
  PROOF_NEEDED: 'auth.proof.needed',
  OWN_PAGE: 'frame.own-page-note',
  FRESH_SIGN_IN: 'auth.error.fresh-sign-in',
  NOT_FROM_HERE: 'auth.error.not-from-here',
  HOUSE_UNREACHABLE: 'auth.error.house-unreachable',
  RECOVERY_RESTRICTED: RECOVERY_RESTRICTED_ERROR_KEY,
} as const;