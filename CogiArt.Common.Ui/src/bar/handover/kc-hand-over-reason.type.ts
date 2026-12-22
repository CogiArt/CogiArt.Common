// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { KcHandOverReasons } from './kc-hand-over-reason.constants';

export type KcHandOverReason = (typeof KcHandOverReasons)[keyof typeof KcHandOverReasons];
