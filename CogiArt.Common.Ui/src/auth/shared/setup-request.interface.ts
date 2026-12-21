// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The body of the first setup: the password, the setup code when the app asks for it and, in the server mode, the id of the
 * authenticator set-up and its current code.
 */
export interface SetupRequest {
  readonly password: string;
  readonly setupCode?: string;
  readonly enrolmentId?: string;
  readonly code?: string;
}