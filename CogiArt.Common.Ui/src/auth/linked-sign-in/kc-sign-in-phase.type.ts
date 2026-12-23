// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { KcSignInPhase } from './kc-sign-in-phase.constants';

export type KcSignInPhaseName = (typeof KcSignInPhase)[keyof typeof KcSignInPhase];
