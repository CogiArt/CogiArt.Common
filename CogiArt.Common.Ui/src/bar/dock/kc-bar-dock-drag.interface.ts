// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { KcBarDockOffset } from './kc-bar-dock-offset.interface';

export interface KcBarDockDrag {
  readonly pointerId: number;
  readonly startX: number;
  readonly startY: number;
  readonly origin: KcBarDockOffset;
}
