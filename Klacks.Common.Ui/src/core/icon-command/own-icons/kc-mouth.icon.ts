// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The icon kc-mouth: a pair of lips, solid, 512 by 512. Own work of the author, licensed AGPL-3.0-only with the repo.
 * Cut-outs are drawn against the winding of the outline so that they stay open under the default fill rule.
 */
import type { IconDefinition, IconName, IconPrefix } from '@fortawesome/fontawesome-svg-core';
import { OWN_ICON_PREFIX, OWN_ICON_SIZE } from './own-icon.constants';

export const KC_MOUTH_ICON: IconDefinition = {
  prefix: OWN_ICON_PREFIX as IconPrefix,
  iconName: 'kc-mouth' as IconName,
  icon: [OWN_ICON_SIZE, OWN_ICON_SIZE, [], '', 'M30 262C70 222 120 196 160 160C190 140 225 150 256 186C287 150 322 140 352 160C392 196 442 222 482 262C440 340 360 400 256 400C152 400 72 340 30 262ZM77 265C88 269 119 283 139 286C159 290 179 283 199 285C218 287 237 298 256 298C275 298 294 287 313 285C333 283 353 290 373 286C393 283 424 269 435 265C445 261 437 262 437 261C437 260 444 259 433 259C422 259 392 263 371 262C351 261 330 254 311 255C292 256 274 266 256 266C238 266 220 256 201 255C182 254 161 261 141 262C120 263 90 259 79 259C68 259 75 260 75 261C75 262 67 261 77 265Z'],
};
