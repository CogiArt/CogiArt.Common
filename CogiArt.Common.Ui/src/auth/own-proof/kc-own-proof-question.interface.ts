// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { KcOwnProofAction } from './kc-own-proof-action.interface';

export interface KcOwnProofQuestion {
  readonly mode: 'confirm' | 'passkey' | 'whole-page' | 'locked' | 'no-authenticator';
  readonly action: KcOwnProofAction | null;
  readonly errorKey: string | null;
  /** Locked: in how many minutes it works again, where the server said it. */
  readonly minutes?: number;
}
