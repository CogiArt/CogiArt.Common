// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { SessionSignedInViaValue } from './session-signed-in-via.constants';

export type SessionSignedInVia = (typeof SessionSignedInViaValue)[keyof typeof SessionSignedInViaValue];
