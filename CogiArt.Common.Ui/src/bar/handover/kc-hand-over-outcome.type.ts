// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { KcHandOverResults } from './kc-hand-over-reason.constants';
import { KcHandOverReason } from './kc-hand-over-reason.type';

export type KcHandOverOutcome = KcHandOverReason | (typeof KcHandOverResults)[keyof typeof KcHandOverResults];
