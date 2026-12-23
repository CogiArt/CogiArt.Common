// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The wire words of the own proof: the API asks for it with the fresh sign-in header and this value, and takes it in the
 * Authorization header under this scheme.
 */
export const OWN_PROOF_VALUE = 'proof';
export const OWN_PROOF_SCHEME = 'KcProof';
export const OWN_PROOF_HEADER = 'Authorization';
