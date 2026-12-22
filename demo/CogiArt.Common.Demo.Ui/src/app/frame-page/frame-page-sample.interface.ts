// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { KcFrameFilterOption, KcFramePage } from '@cogiart/common/frame';

export interface FramePageSample {
  readonly logoLabel: string;
  readonly searchPlaceholder: string;
  readonly pages: readonly KcFramePage[];
  readonly filterOptions: readonly KcFrameFilterOption[];
}
