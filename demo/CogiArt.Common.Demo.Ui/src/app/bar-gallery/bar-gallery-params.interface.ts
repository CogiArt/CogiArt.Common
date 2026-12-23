// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ThemeMode } from '@cogiart/common/theme';

export interface BarGalleryParams {
  readonly active: boolean;
  readonly theme: ThemeMode;
  readonly hint: boolean;
  readonly narrow: boolean;
  readonly panel: boolean;
}
