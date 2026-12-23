// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * How long a window waits for the client shell's own value after it told the shell the stored one, before it shows the stored one:
 * the shell answers only when it already has a value, so silence means the stored one is the start value.
 */
export const KC_SHELL_APPEARANCE_ANSWER_MS = 1000;
