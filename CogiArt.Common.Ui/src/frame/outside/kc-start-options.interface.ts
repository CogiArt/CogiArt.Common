// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface KcStartOptions {
  /** The app's chat page is built on kc-panel-frame alone, so a frame may draw the card and the head around it. */
  readonly panelOutside?: boolean;
}
