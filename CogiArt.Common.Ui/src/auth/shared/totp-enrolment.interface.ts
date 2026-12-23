// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * A started authenticator set-up: the secret (shown once, for typing it in by hand), the otpauth address the QR code holds, when it
 * expires and, for the first setup of the server mode, the id the setup sends back.
 */
export interface TotpEnrolment {
  readonly secret: string;
  readonly otpAuthUri: string;
  readonly expiresUtc: string;
  readonly ownProof?: boolean;
  readonly enrolmentId: string | null;
}