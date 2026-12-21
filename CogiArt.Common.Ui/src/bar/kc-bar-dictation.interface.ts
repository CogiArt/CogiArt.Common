// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { KcBarOrigin } from './provenance/kc-bar-origin.type';

export interface KcBarDictation {
  readonly text: string;
  readonly origin: KcBarOrigin;
  readonly beforeCleanup: string | null;
}
