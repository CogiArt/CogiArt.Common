// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The mark of a refusal of the recovery restriction: the API answers 403 with this header when the session was opened with a recovery
 * code and may not do the action.
 */
export const RECOVERY_RESTRICTED_HEADER = 'X-Kc-Restricted';
export const RECOVERY_RESTRICTED = 'recovery';
