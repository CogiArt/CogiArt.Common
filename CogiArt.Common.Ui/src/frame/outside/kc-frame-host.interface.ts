// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { KcFrameMount } from './kc-frame-contract';

export interface KcFrameHost {
  register(mount: KcFrameMount): void;
}
