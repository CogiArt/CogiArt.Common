// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The three neutral roles of the bar with, in this one place, the stripe token, the stripe class and the icon of each role.
 * The stripe class is styled in kc-bar.component.scss from the token named here.
 */
import { COMMAND_ICONS } from '../core';

export const KcBarRole = { LISTEN: 'listen', WRITE: 'write', CONDUCT: 'conduct' } as const;

export const KC_BAR_ROLE_STYLES = {
  [KcBarRole.LISTEN]: { stripeToken: '--kcRoleStripeListen', stripeClass: 'kc-bar-role-listen', icon: COMMAND_ICONS.roleListen },
  [KcBarRole.WRITE]: { stripeToken: '--kcRoleStripeWrite', stripeClass: 'kc-bar-role-write', icon: COMMAND_ICONS.roleWrite },
  [KcBarRole.CONDUCT]: { stripeToken: '--kcRoleStripeConduct', stripeClass: 'kc-bar-role-conduct', icon: COMMAND_ICONS.roleConduct },
} as const;
