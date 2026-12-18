// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Where the owner stands: no owner yet (the setup page), signed out or signed in.
 */
export type SessionStateName = 'SetupRequired' | 'SignedOut' | 'SignedIn';