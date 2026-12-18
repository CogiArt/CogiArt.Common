// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The body of the sign-in: the password and either an authenticator code or a recovery code (never both).
 */
export interface SignInRequest {
  readonly password: string;
  readonly code?: string;
  readonly recoveryCode?: string;
}