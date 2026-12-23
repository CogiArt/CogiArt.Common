// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ThemeMode } from '@cogiart/common/theme';

export interface SectionsPageParams {
  readonly active: boolean;
  readonly theme: ThemeMode;
  readonly variant: 'rows' | 'silent' | 'plain';
  readonly view: 'settings' | 'profile';
}
