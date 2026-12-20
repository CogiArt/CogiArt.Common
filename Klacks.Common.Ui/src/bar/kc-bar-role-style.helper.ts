// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Looks up the stripe token, stripe class and icon of a bar role and throws a clear English error for a role the library does not know.
 * @param role - The role name as the app passed it
 */
import { KC_BAR_ROLE_STYLES } from './kc-bar-role.constants';
import { KcBarRoleName } from './kc-bar-role.type';

export const kcBarRoleStyle = (role: KcBarRoleName): (typeof KC_BAR_ROLE_STYLES)[KcBarRoleName] => {
  const style = (KC_BAR_ROLE_STYLES as Record<string, (typeof KC_BAR_ROLE_STYLES)[KcBarRoleName] | undefined>)[role];
  if (style === undefined) {
    throw new Error(`Unknown bar role "${role}"; expected one of: ${Object.keys(KC_BAR_ROLE_STYLES).join(', ')}`);
  }
  return style;
};
