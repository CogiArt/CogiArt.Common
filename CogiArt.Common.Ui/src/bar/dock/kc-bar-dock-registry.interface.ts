// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import type { KcBarComponent } from '../kc-bar.component';

export interface KcBarDockRegistry {
  /** Connects the grip and the fold command of a bar inside the dock; returns what disconnects it. */
  attach(bar: KcBarComponent): () => void;
}
