// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The answer of GET session: the state, the password length rules, whether the setup asks for the setup code, whether the sign-in
 * asks for an authenticator code (the owner has one, or the server mode needs one), and the hosting mode.
 */
import { SessionStateName } from './session-state-name.type';

export interface SessionState {
  readonly state: SessionStateName;
  readonly passwordMinLength: number;
  readonly passwordMaxLength: number;
  readonly setupCodeRequired: boolean;
  readonly secondFactorRequired: boolean;
  readonly passkeysEnabled: boolean;
  readonly serverMode: boolean;
}