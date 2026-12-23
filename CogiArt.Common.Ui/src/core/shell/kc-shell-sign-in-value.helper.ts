// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The shape of the values of a shared sign-in that a page takes from the shell: the request, the release value and the number of
 * a message. A value outside its characters or length never reaches an address or a server. The number of a message is a random
 * string of the shell that goes back unchanged, encoded.
 * @param value - What the shell posted
 */
const SIGN_IN_CHARACTERS = /^[A-Za-z0-9._~-]+$/;
const REQUEST_MAX_LENGTH = 1024;
const RELEASE_MAX_LENGTH = 256;
const REF_MAX_LENGTH = 256;

const fits = (value: unknown, maxLength: number): value is string =>
  typeof value === 'string' && value.length <= maxLength && SIGN_IN_CHARACTERS.test(value);

export const isSignInRequest = (value: unknown): value is string => fits(value, REQUEST_MAX_LENGTH);
export const isSignInRelease = (value: unknown): value is string => fits(value, RELEASE_MAX_LENGTH);
export const isSignInRef = (value: unknown): value is string => typeof value === 'string' && value !== '' && value.length <= REF_MAX_LENGTH;
