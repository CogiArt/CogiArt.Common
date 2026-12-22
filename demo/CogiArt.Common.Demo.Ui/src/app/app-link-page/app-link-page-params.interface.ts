// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { KcBarRoleName } from '@cogiart/common/bar';
import { ThemeMode } from '@cogiart/common/theme';
import { AppLinkPageState } from './app-link-page-state.type';

export interface AppLinkPageParams {
  readonly active: boolean;
  readonly theme: ThemeMode;
  readonly state: AppLinkPageState;
  readonly code: boolean;
  readonly role: KcBarRoleName | null;
}
