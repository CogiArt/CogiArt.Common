// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { KcShellRoleName } from './kc-shell-role-name.type';

export interface KcShellRole {
  readonly role: KcShellRoleName;
  readonly name: string;
  readonly state: 'answers' | 'silent';
  readonly handover: boolean;
}
