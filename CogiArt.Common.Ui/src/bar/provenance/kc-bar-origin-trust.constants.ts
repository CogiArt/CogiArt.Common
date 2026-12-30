// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * How far an origin is trusted, higher is more trusted; used to resolve an ambiguous deletion so that the text left over is the least trusted.
 * The values are added up there: typed text weighs twice as much as dictated text.
 */
import { KcBarOrigin } from './kc-bar-origin.constants';
import { KcBarOrigin as KcBarOriginType } from './kc-bar-origin.type';

const TRUST_FOREIGN = 0;
const TRUST_HEARD = 1;
const TRUST_DICTATED = 2;
const TRUST_TYPED = 4;

export const KC_BAR_ORIGIN_TRUST: Readonly<Record<KcBarOriginType, number>> = {
  [KcBarOrigin.FOREIGN]: TRUST_FOREIGN,
  [KcBarOrigin.HEARD]: TRUST_HEARD,
  [KcBarOrigin.DICTATED]: TRUST_DICTATED,
  [KcBarOrigin.TYPED]: TRUST_TYPED,
};
