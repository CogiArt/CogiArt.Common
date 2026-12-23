// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * What the proof dialog names for a request. Null (an app's own route): the general text only.
 */
import { HttpContextToken } from '@angular/common/http';
import { KcOwnProofAction } from './kc-own-proof-action.interface';

export const KC_OWN_PROOF_ACTION = new HttpContextToken<KcOwnProofAction | null>(() => null);
