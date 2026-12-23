// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * True only when the API says the session came from the source of the shared sign-in; no state or no value counts as own password.
 * @param state - The session state of the app
 */
import { SessionSignedInViaValue } from './session-signed-in-via.constants';
import { SessionState } from './session-state.interface';

export const isLinkedSession = (state: SessionState | null | undefined): boolean => state?.signedInVia === SessionSignedInViaValue.SOURCE;
