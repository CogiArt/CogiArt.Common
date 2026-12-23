// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { SessionOpenedByValue } from './session-opened-by.constants';

export type SessionOpenedBy = (typeof SessionOpenedByValue)[keyof typeof SessionOpenedByValue];
