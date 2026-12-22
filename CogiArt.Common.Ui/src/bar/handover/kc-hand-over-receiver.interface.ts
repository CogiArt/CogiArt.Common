// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { KcHandOverRefusal } from './kc-hand-over-refusal.type';
import { KcHandOver } from './kc-hand-over.interface';

export interface KcHandOverReceiver {
  /** Says at once, changing nothing, why the app cannot take the text now, or null. */
  check(handOver: KcHandOver): KcHandOverRefusal | null;
  /** Puts the text in: send submits these runs, move appends them to the field. */
  commit(handOver: KcHandOver): void;
}
