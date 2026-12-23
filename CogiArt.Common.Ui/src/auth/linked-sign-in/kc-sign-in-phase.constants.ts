// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Where the shared sign-in of an asking app stands: nothing tried yet, asking silently, waiting for the person, the person is
 * needed (button), signed in, only the app's own sign-in is left, or it is left because the
 * source cannot be reached right now.
 */
export const KcSignInPhase = {
  IDLE: 'idle',
  OPENING: 'opening',
  WAITING: 'waiting',
  NEEDS_PERSON: 'needs-person',
  SIGNED_IN: 'signed-in',
  OWN_SIGN_IN: 'own-sign-in',
  SOURCE_UNREACHABLE: 'source-unreachable',
} as const;
