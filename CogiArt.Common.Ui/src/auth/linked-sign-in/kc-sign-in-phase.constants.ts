// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Where the shared sign-in of an asking app stands: nothing tried yet, asking silently, waiting for the person, the person is
 * needed (button), signed in, or only the app's own sign-in is left.
 */
export const KcSignInPhase = {
  IDLE: 'idle',
  OPENING: 'opening',
  WAITING: 'waiting',
  NEEDS_PERSON: 'needs-person',
  SIGNED_IN: 'signed-in',
  OWN_SIGN_IN: 'own-sign-in',
} as const;
