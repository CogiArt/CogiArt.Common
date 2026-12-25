// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { KcSessionKindValue } from './kc-session-kind.constants';

export type KcSessionKind = (typeof KcSessionKindValue)[keyof typeof KcSessionKindValue];
