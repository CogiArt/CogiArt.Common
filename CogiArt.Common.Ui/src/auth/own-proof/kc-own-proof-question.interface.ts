// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { KcOwnProofAction } from './kc-own-proof-action.interface';

export interface KcOwnProofQuestion {
  readonly mode: 'confirm' | 'locked' | 'no-authenticator';
  readonly action: KcOwnProofAction | null;
  readonly errorKey: string | null;
}
