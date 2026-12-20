// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { KcBarRole } from './kc-bar-role.constants';

export type KcBarRoleName = (typeof KcBarRole)[keyof typeof KcBarRole];
