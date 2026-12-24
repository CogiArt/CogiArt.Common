// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The one form in which the pages compare and send the number of an attempt: 32 lower-case hex characters, as the request in the
 * address writes it. The app's server may write it with hyphens.
 * @param attemptId - The number in either form
 */
export const kcHouseAttemptId = (attemptId: string): string => attemptId.replaceAll('-', '').toLowerCase();
