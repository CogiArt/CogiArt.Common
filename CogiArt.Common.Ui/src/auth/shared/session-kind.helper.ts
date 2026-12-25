// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The kind of the session for the texts that depend on it. An emergency link counts before the house, because only an app that signs
 * in at the house has one.
 * @param state - What the session state says; null counts as a sign-in of the app itself
 */
import { KcSessionKind, KcSessionKindValue } from '../../core';
import { SessionSignedInViaValue } from './session-signed-in-via.constants';
import { SessionState } from './session-state.interface';

export function kcSessionKindOf(state: Pick<SessionState, 'signedInVia' | 'signInAtHouse'> | null): KcSessionKind {
  if (state?.signedInVia === SessionSignedInViaValue.EMERGENCY_LINK) return KcSessionKindValue.EMERGENCY_LINK;
  return state?.signInAtHouse === true ? KcSessionKindValue.HOUSE : KcSessionKindValue.OWN;
}
