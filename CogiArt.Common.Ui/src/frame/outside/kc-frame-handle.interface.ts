// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { KcFrameAction } from './kc-frame-contract';

export interface KcFrameHandle {
  navigate(path: string): void;
  setVisible(visible: boolean): void;
  act(action: KcFrameAction): void;
  unsaved(): boolean;
  destroy(): void;
}
