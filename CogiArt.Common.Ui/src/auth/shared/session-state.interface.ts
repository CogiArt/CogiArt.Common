// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The answer of GET session: the state, the password length rules, whether the setup asks for the setup code, whether the sign-in
 * asks for an authenticator code (the owner has one, or the server mode needs one), and the hosting mode.
 * signedInVia says whether the session came from the source of the shared sign-in, from the own password or from an emergency link; an
 * API that does not say counts as own password (isLinkedSession). A session of an emergency link is always recoveryRestricted. signInAtHouse: the app takes no password of its own.
 */
import { SessionSignedInVia } from './session-signed-in-via.type';
import { SessionStateName } from './session-state-name.type';

export interface SessionState {
  readonly state: SessionStateName;
  readonly passwordMinLength: number;
  readonly passwordMaxLength: number;
  readonly setupCodeRequired: boolean;
  readonly secondFactorRequired: boolean;
  readonly passkeysEnabled: boolean;
  readonly serverMode: boolean;
  readonly signedInVia?: SessionSignedInVia;
  readonly recoveryRestricted?: boolean;
  readonly signInAtHouse?: boolean;
}