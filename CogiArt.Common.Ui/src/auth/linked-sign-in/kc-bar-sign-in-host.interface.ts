// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { KcShellSignOutHost } from './kc-shell-sign-out-host.interface';

export interface KcBarSignInHost {
  /** Reads signals: the bar knows it has no session (false while unknown, during setup and in a plain browser). */
  signedOut(): boolean;
  /** The app's own way to the sign-in, for when the client can not give a session. */
  ownSignIn(): void;
  /** An attempt opened a session; the app loads its session state. */
  signedIn?(): void;
  /** The app's session for a sign-out of the whole client; left out where the app registers it itself. */
  readonly signOut?: KcShellSignOutHost;
}
