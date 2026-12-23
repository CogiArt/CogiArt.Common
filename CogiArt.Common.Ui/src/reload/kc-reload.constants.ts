// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Where the window remembers which addresses it loaded after an update, and for how long such an address is not loaded again by itself.
 */
export const KC_RELOAD_MARKS_KEY = 'kc.reload-after-update';
export const KC_RELOAD_GUARD_MS = 60_000;
