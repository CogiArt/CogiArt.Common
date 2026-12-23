// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Why the page is not reloaded by itself: something unsaved would be lost, or reloading did not help or cannot work now.
 */
export type KcReloadReason = 'unsaved' | 'failed';
