// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { KC_SHELL_HOME } from './kc-shell-message.constants';
import { KcShellRoleName } from './kc-shell-role-name.type';

export type KcShellPlaceName = KcShellRoleName | typeof KC_SHELL_HOME;
