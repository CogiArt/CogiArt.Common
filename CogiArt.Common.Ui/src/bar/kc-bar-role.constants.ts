// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The three neutral roles of the bar with, in this one place, the stripe token, the stripe class and the icon component of each role.
 * The class (the name keeps its older word stripe) colours the border of the bar row and the circle from the token named here.
 */
import { KcIconBrainComponent } from './icons/kc-icon-brain.component';
import { KcIconEarComponent } from './icons/kc-icon-ear.component';
import { KcIconEyeComponent } from './icons/kc-icon-eye.component';
import { KcIconMouthComponent } from './icons/kc-icon-mouth.component';

export const KcBarRole = { LISTEN: 'listen', WRITE: 'write', CONDUCT: 'conduct', RESEARCH: 'research' } as const;

export const KC_BAR_ROLE_STYLES = {
  [KcBarRole.LISTEN]: { stripeToken: '--kcRoleStripeListen', stripeClass: 'kc-bar-role-listen', icon: KcIconEarComponent },
  [KcBarRole.WRITE]: { stripeToken: '--kcRoleStripeWrite', stripeClass: 'kc-bar-role-write', icon: KcIconMouthComponent },
  [KcBarRole.CONDUCT]: { stripeToken: '--kcRoleStripeConduct', stripeClass: 'kc-bar-role-conduct', icon: KcIconBrainComponent },
  [KcBarRole.RESEARCH]: { stripeToken: '--kcRoleStripeResearch', stripeClass: 'kc-bar-role-research', icon: KcIconEyeComponent },
} as const;
