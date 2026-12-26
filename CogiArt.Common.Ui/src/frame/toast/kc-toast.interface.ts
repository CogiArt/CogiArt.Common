// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { KcBarRoleName } from '../../bar/kc-bar-role.type';
import { KcToastAction } from './kc-toast-action.interface';
import { KcToastKind } from './kc-toast-kind.type';

export interface KcToast {
  readonly id: number;
  readonly kind: KcToastKind;
  readonly text: string;
  readonly action?: KcToastAction;
  /** The app it comes from, where a frame shows the toasts of several. */
  readonly app?: KcBarRoleName;
}
