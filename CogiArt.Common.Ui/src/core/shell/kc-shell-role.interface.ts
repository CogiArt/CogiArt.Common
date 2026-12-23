// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { KcShellRoleName } from './kc-shell-role-name.type';

export interface KcShellRole {
  /** A role this library does not know stays in the list, so its reported name can be shown. */
  readonly role: KcShellRoleName | (string & {});
  readonly name: string;
  readonly state: 'answers' | 'silent';
  readonly handover: boolean;
}
