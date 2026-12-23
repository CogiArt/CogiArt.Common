// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { KcShellPlaceName } from './kc-shell-place-name.type';

export interface KcShellSourcePlace {
  readonly role: KcShellPlaceName;
  readonly name: string;
}
