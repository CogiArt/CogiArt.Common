// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Where a session came from: the source of the shared sign-in, the app's own password, or an emergency link root created.
 */
export const SessionSignedInViaValue = { SOURCE: 'Source', PASSWORD: 'Password', EMERGENCY_LINK: 'EmergencyLink' } as const;
