// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { KcFrameHandle } from '../outside/kc-frame-handle.interface';

/** An app the frame has mounted, with the global stylesheets that may only apply while it is in front. */
export interface KcLoadedApp {
  readonly handle: KcFrameHandle;
  readonly styles: readonly HTMLLinkElement[];
}
