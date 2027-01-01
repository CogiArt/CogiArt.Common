// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { Observable } from 'rxjs';

/** windows: the name under which the windows of this app tell each other about a sign-out; without it they do not. */
export interface KcShellSignOutHost {
  readonly windows?: string;
  endSession(): Observable<unknown>;
  showSignedOut(): void;
}
