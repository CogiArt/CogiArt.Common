// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { KcBarOrigin } from './kc-bar-origin.type';

export interface KcBarRun {
  readonly origin: KcBarOrigin;
  readonly text: string;
}
