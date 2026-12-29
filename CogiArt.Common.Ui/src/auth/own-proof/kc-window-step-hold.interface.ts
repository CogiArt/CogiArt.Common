// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { KcOwnProofAction } from './kc-own-proof-action.interface';

export interface KcWindowStepHold {
  readonly action: KcOwnProofAction;
  readonly method: 'GET' | 'POST' | 'PUT' | 'DELETE';
  readonly path: string;
}
