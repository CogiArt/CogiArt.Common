// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Why a hand-over did not happen (the fixed words of the shell, plus the page's own failed, speech-timeout and speech-failed) and the other
 * ways a hand-over can end.
 */
export const KcHandOverReasons = {
  NOT_FRONT: 'not-front',
  INVALID: 'invalid',
  DUPLICATE: 'duplicate',
  TOO_LONG: 'too-long',
  BUSY: 'busy',
  NOT_ALLOWED: 'not-allowed',
  UNAVAILABLE: 'unavailable',
  OLD_PAGE: 'old-page',
  TIMEOUT: 'timeout',
  SIGNED_OUT: 'signed-out',
  NOT_READY: 'not-ready',
  SPEECH_TIMEOUT: 'speech-timeout',
  SPEECH_FAILED: 'speech-failed',
  FAILED: 'failed',
} as const;

export const KcHandOverResults = { TAKEN: 'taken', EMPTY: 'empty', UNSUPPORTED: 'unsupported', SWITCHED: 'switched' } as const;
