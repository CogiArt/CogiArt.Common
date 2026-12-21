// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * How far an origin is trusted, higher is more trusted; used to resolve an ambiguous deletion so that the text left over is the least trusted.
 */
import { KcBarOrigin } from './kc-bar-origin.constants';
import { KcBarOrigin as KcBarOriginType } from './kc-bar-origin.type';

const TRUST_FOREIGN = 0;
const TRUST_DICTATED = 1;
const TRUST_TYPED = 2;

export const KC_BAR_ORIGIN_TRUST: Readonly<Record<KcBarOriginType, number>> = {
  [KcBarOrigin.FOREIGN]: TRUST_FOREIGN,
  [KcBarOrigin.DICTATED]: TRUST_DICTATED,
  [KcBarOrigin.TYPED]: TRUST_TYPED,
};
