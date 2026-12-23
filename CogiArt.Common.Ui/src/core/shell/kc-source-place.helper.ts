// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Where the shell has the source of the shared settings, and the name to show for it. A listed app that carries the source's
 * name is the source. Else, with a house set up, the house is, and only the connection can name it: the shell never lists it.
 * Without a house the app that listens is the source, as before there was one. Null when none of this applies.
 * @param roles - The shell's list, or null before it was sent
 * @param sourceName - The name of the source as the connection says it, or null when this page does not know it
 * @param house - The shell announces a house
 */
import { isKcShellAppRole } from './kc-shell-app-role.helper';
import { KC_SHELL_HOME, KcShellRoleNames } from './kc-shell-message.constants';
import { KcShellRole } from './kc-shell-role.interface';
import { KcShellSourcePlace } from './kc-shell-source-place.interface';

export function kcSourcePlace(roles: readonly KcShellRole[] | null, sourceName: string | null, house: boolean): KcShellSourcePlace | null {
  const named = roles?.find((entry) => entry.name === sourceName);
  if (named !== undefined && isKcShellAppRole(named.role)) return { role: named.role, name: named.name };
  if (house) return sourceName === null ? null : { role: KC_SHELL_HOME, name: sourceName };
  const ear = roles?.find((entry) => entry.role === KcShellRoleNames.LISTEN);
  return ear === undefined ? null : { role: KcShellRoleNames.LISTEN, name: sourceName ?? ear.name };
}
