// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The wire words of the own proof: the API asks for it with the fresh sign-in header and this value, and takes it in the
 * Authorization header under this scheme.
 */
/** Marks the requests of a protected window: the server then asks for the proof in any case. */
export const WINDOW_STEP_HEADER = 'X-Kc-Window-Step';
export const OWN_PROOF_VALUE = 'proof';
export const OWN_PROOF_SCHEME = 'KcProof';
export const OWN_PROOF_HEADER = 'Authorization';
