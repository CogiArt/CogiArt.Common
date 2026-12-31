// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Waits of the sign-out: how long after the signal to the shell the app may be shown as signed out, so that a reload or a new
 * document cannot swallow the signal, how long the own server may take to answer, and the pauses before the session is ended again when the own server could not be reached.
 */
export const KC_SHOW_SIGNED_OUT_DELAY_MS = 250;
export const KC_SIGN_OUT_WAIT_MS = 5_000;
export const KC_SIGNED_OUT_RETRY_DELAYS_MS: readonly number[] = [2_000, 5_000, 15_000];
