// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { KcHouseReason } from './kc-house-reason.type';

export type KcHouseAnswer =
  | { readonly status: 'done'; readonly release: string; readonly returnAddress: string | null; readonly restricted?: true }
  | { readonly status: 'ask'; readonly appName: string }
  | { readonly status: 'refused'; readonly reason: KcHouseReason }
  | { readonly status: 'signed-out' | 'paused' };
