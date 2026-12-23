// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The line each right of a link code is shown with, and the key of a right.
 * @param right - A stored right, as the API names it
 */
export const appLinkRightKey = (right: string): string => `app-link.clients.right.${right}`;
