// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { Observable } from 'rxjs';

/**
 * windows: the name under which the windows of this app tell each other about a sign-out; without it they do not.
 * showSignedOut gets true when another window ended the session: that window has told the others, so nothing is passed on.
 */
export interface KcShellSignOutHost {
  readonly windows?: string;
  endSession(): Observable<unknown>;
  showSignedOut(elsewhere?: boolean): void;
}
