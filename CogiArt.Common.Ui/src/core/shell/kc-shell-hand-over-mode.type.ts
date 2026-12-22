// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { KcShellHandOverMode } from './kc-shell-message.constants';

export type KcShellHandOverModeName = (typeof KcShellHandOverMode)[keyof typeof KcShellHandOverMode];
