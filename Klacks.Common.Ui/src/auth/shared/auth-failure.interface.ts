// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * A refused request of the Auth area as the cards show it: the i18n key, the seconds to wait (429) and whether the API asks for a
 * fresh sign-in first (403 with the fresh sign-in header).
 */
export interface AuthFailure {
  readonly errorKey: string;
  readonly retryAfterSeconds: number | null;
  readonly freshSignInRequired: boolean;
}