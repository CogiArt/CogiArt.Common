// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { Observable } from 'rxjs';

export interface KcShellSignOutHost {
  endSession(): Observable<unknown>;
  showSignedOut(): void;
}
