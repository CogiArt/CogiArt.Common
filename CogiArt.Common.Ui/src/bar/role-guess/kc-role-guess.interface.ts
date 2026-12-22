// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { KcBarRoleName } from '../kc-bar-role.type';
import { KcRoleGuessReason } from './kc-role-guess-reason.type';

export interface KcRoleGuess {
  readonly role: KcBarRoleName;
  readonly switches: boolean;
  readonly reason: KcRoleGuessReason;
}
