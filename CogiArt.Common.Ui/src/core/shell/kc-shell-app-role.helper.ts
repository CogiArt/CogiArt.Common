// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Whether a value names the role of one of the apps. The house and a role this library does not know do not.
 * @param value - Anything, as it came from the shell
 */
import { KcShellRoleNames } from './kc-shell-message.constants';
import { KcShellRoleName } from './kc-shell-role-name.type';

const APP_ROLES: ReadonlySet<unknown> = new Set(Object.values(KcShellRoleNames));

export const isKcShellAppRole = (value: unknown): value is KcShellRoleName => APP_ROLES.has(value);
