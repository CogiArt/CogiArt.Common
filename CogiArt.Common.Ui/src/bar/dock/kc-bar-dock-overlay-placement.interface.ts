// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { KcBarDockSide } from './kc-bar-dock-side.type';

export interface KcBarDockOverlayPlacement {
  readonly side: KcBarDockSide;
  readonly space: number;
}
