// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { KcBarRoleName } from '@cogiart/common/bar';
import { ThemeMode } from '@cogiart/common/theme';

export interface FramePageParams {
  readonly active: boolean;
  readonly theme: ThemeMode;
  readonly role: KcBarRoleName;
  readonly parts: boolean;
  readonly panelOpen: boolean;
  readonly problem: boolean;
  readonly concealed: boolean;
}
