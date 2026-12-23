// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The authenticator state of the owner: on or off, since when, how many recovery codes are left, whether it may be removed (not in the
 * server mode) and whether a renewal asks for a current code (not after a sign-in with a recovery code).
 */
export interface SecondFactorStatus {
  readonly totpEnabled: boolean;
  readonly totpEnrolledUtc: string | null;
  readonly recoveryCodesLeft: number;
  readonly canDisable: boolean;
  readonly replaceNeedsCurrentCode: boolean;
  readonly ownProof?: boolean;
}