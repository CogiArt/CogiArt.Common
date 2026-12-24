// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { KcHouseAsk } from './kc-house-ask.type';
import { KcHouseKind } from './kc-house-kind.type';

export interface KcHouseShown {
  readonly ask: KcHouseAsk;
  readonly kind: KcHouseKind;
}
